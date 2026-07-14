#import <Foundation/Foundation.h>
#import <CoreLocation/CoreLocation.h>
#import <UIKit/UIKit.h>

#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wdeprecated-declarations"

extern "C" void UnitySendMessage(const char *obj, const char *method, const char *msg);

@interface LabSafetyIBeaconScanner : NSObject <CLLocationManagerDelegate>
@property(nonatomic, strong) CLLocationManager *locationManager;
@property(nonatomic, strong) NSUUID *beaconUUID;
@property(nonatomic, strong) CLBeaconRegion *legacyRegion;
@property(nonatomic, strong) id rangingConstraint;
@property(nonatomic, copy) NSString *gameObjectName;
@property(nonatomic, copy) NSString *payloadMethodName;
@property(nonatomic, copy) NSString *statusMethodName;
@property(nonatomic, copy) NSString *headingMethodName;
@property(nonatomic, assign) BOOL requestedStart;
@property(nonatomic, assign) CLDeviceOrientation lastHeadingOrientation;
@end

@implementation LabSafetyIBeaconScanner

+ (instancetype)shared
{
    static LabSafetyIBeaconScanner *scanner = nil;
    static dispatch_once_t onceToken;
    dispatch_once(&onceToken, ^{
        scanner = [[LabSafetyIBeaconScanner alloc] init];
    });
    return scanner;
}

- (instancetype)init
{
    self = [super init];
    if (self)
    {
        _locationManager = [[CLLocationManager alloc] init];
        _locationManager.delegate = self;
        _locationManager.headingFilter = 1.0;
        _lastHeadingOrientation = CLDeviceOrientationPortrait;
    }
    return self;
}

- (void)startWithUUID:(NSString *)uuidString
           gameObject:(NSString *)gameObjectName
        payloadMethod:(NSString *)payloadMethodName
         statusMethod:(NSString *)statusMethodName
        headingMethod:(NSString *)headingMethodName
{
    self.gameObjectName = gameObjectName;
    self.payloadMethodName = payloadMethodName;
    self.statusMethodName = statusMethodName;
    self.headingMethodName = headingMethodName;
    self.beaconUUID = [[NSUUID alloc] initWithUUIDString:uuidString];
    self.requestedStart = YES;

    if (self.beaconUUID == nil)
    {
        [self sendStatus:@"iBeacon scanner unavailable: invalid UUID."];
        return;
    }

    if (![CLLocationManager isRangingAvailable])
    {
        [self sendStatus:@"iBeacon ranging is not available on this device."];
        return;
    }

    CLAuthorizationStatus status = [CLLocationManager authorizationStatus];
    if (status == kCLAuthorizationStatusNotDetermined)
    {
        [self sendStatus:@"iBeacon scanner requesting location permission."];
        [self.locationManager requestWhenInUseAuthorization];
        return;
    }

    if (![self isAuthorized:status])
    {
        [self sendStatus:@"iBeacon scanner blocked: location permission denied."];
        return;
    }

    [self startRanging];
}

- (void)stop
{
    self.requestedStart = NO;
    [self.locationManager stopUpdatingHeading];
    [[UIDevice currentDevice] endGeneratingDeviceOrientationNotifications];
    if (@available(iOS 13.0, *))
    {
        if (self.rangingConstraint != nil)
        {
            [self.locationManager stopRangingBeaconsSatisfyingConstraint:self.rangingConstraint];
        }
    }
    else
    {
        if (self.legacyRegion != nil)
        {
            [self.locationManager stopRangingBeaconsInRegion:self.legacyRegion];
        }
    }

    [self sendStatus:@"iBeacon scanner stopped."];
}

- (void)startRanging
{
    if (self.beaconUUID == nil)
    {
        return;
    }

    [[UIDevice currentDevice] beginGeneratingDeviceOrientationNotifications];
    [self updateHeadingOrientation];
    if ([CLLocationManager headingAvailable])
    {
        [self.locationManager startUpdatingHeading];
    }

    if (@available(iOS 13.0, *))
    {
        CLBeaconIdentityConstraint *constraint = [[CLBeaconIdentityConstraint alloc] initWithUUID:self.beaconUUID];
        self.rangingConstraint = constraint;
        [self.locationManager startRangingBeaconsSatisfyingConstraint:constraint];
    }
    else
    {
        self.legacyRegion = [[CLBeaconRegion alloc] initWithProximityUUID:self.beaconUUID identifier:@"LabSafetyBeacons"];
        [self.locationManager startRangingBeaconsInRegion:self.legacyRegion];
    }

    [self sendStatus:@"iBeacon scanner running."];
}

- (BOOL)updateHeadingOrientation
{
    UIDeviceOrientation deviceOrientation = [UIDevice currentDevice].orientation;
    CLDeviceOrientation headingOrientation = self.lastHeadingOrientation;
    switch (deviceOrientation)
    {
        case UIDeviceOrientationPortrait:
            headingOrientation = CLDeviceOrientationPortrait;
            break;
        case UIDeviceOrientationPortraitUpsideDown:
            headingOrientation = CLDeviceOrientationPortraitUpsideDown;
            break;
        case UIDeviceOrientationLandscapeLeft:
            headingOrientation = CLDeviceOrientationLandscapeLeft;
            break;
        case UIDeviceOrientationLandscapeRight:
            headingOrientation = CLDeviceOrientationLandscapeRight;
            break;
        default:
            break;
    }

    if (headingOrientation == self.lastHeadingOrientation &&
        self.locationManager.headingOrientation == headingOrientation)
    {
        return NO;
    }

    self.lastHeadingOrientation = headingOrientation;
    self.locationManager.headingOrientation = headingOrientation;
    return YES;
}

- (BOOL)isAuthorized:(CLAuthorizationStatus)status
{
    return status == kCLAuthorizationStatusAuthorizedAlways || status == kCLAuthorizationStatusAuthorizedWhenInUse;
}

- (void)locationManagerDidChangeAuthorization:(CLLocationManager *)manager
{
    if (!self.requestedStart)
    {
        return;
    }

    CLAuthorizationStatus status = [CLLocationManager authorizationStatus];
    if ([self isAuthorized:status])
    {
        [self startRanging];
    }
    else if (status != kCLAuthorizationStatusNotDetermined)
    {
        [self sendStatus:@"iBeacon scanner blocked: location permission denied."];
    }
}

- (void)locationManager:(CLLocationManager *)manager didChangeAuthorizationStatus:(CLAuthorizationStatus)status
{
    if (!self.requestedStart)
    {
        return;
    }

    if ([self isAuthorized:status])
    {
        [self startRanging];
    }
    else if (status != kCLAuthorizationStatusNotDetermined)
    {
        [self sendStatus:@"iBeacon scanner blocked: location permission denied."];
    }
}

- (void)locationManager:(CLLocationManager *)manager didFailWithError:(NSError *)error
{
    NSString *message = [NSString stringWithFormat:@"iBeacon scanner error: %@", error.localizedDescription ?: @"unknown error"];
    [self sendStatus:message];
}

- (void)locationManager:(CLLocationManager *)manager didUpdateHeading:(CLHeading *)newHeading
{
    if ([self updateHeadingOrientation])
    {
        return;
    }

    if (newHeading.headingAccuracy < 0.0)
    {
        return;
    }

    CLLocationDirection heading = newHeading.trueHeading >= 0.0
        ? newHeading.trueHeading
        : newHeading.magneticHeading;
    NSString *json = [NSString stringWithFormat:@"{\"heading\":%.3f,\"accuracy\":%.3f,\"source\":\"iOS CoreLocation\"}",
        heading,
        newHeading.headingAccuracy];
    [self sendHeading:json];
}

- (BOOL)locationManagerShouldDisplayHeadingCalibration:(CLLocationManager *)manager
{
    return NO;
}

- (void)locationManager:(CLLocationManager *)manager didRangeBeacons:(NSArray<CLBeacon *> *)beacons inRegion:(CLBeaconRegion *)region
{
    [self sendBeacons:beacons];
}

- (void)locationManager:(CLLocationManager *)manager didRangeBeacons:(NSArray<CLBeacon *> *)beacons satisfyingConstraint:(CLBeaconIdentityConstraint *)beaconConstraint API_AVAILABLE(ios(13.0))
{
    [self sendBeacons:beacons];
}

- (void)sendBeacons:(NSArray<CLBeacon *> *)beacons
{
    if (beacons.count == 0)
    {
        [self sendStatus:@"iBeacon scanner running: no beacons in range."];
        return;
    }

    NSMutableString *json = [NSMutableString stringWithString:@"{\"source\":\"iOS iBeacon\",\"readings\":["];
    BOOL added = NO;
    for (CLBeacon *beacon in beacons)
    {
        if (beacon.rssi == 0)
        {
            continue;
        }

        if (added)
        {
            [json appendString:@","];
        }

        double distance = beacon.accuracy >= 0.0 ? beacon.accuracy : 0.0;
        double confidence = [self confidenceForRssi:beacon.rssi distance:distance];
        [json appendFormat:@"{\"uuid\":\"%@\",\"major\":%@,\"minor\":%@,\"rssi\":%ld,\"distanceMeters\":%.3f,\"confidence\":%.3f}",
            beacon.UUID.UUIDString,
            beacon.major,
            beacon.minor,
            (long)beacon.rssi,
            distance,
            confidence];
        added = YES;
    }

    [json appendString:@"]}"];
    if (!added)
    {
        [self sendStatus:@"iBeacon scanner running: no usable RSSI readings."];
        return;
    }

    [self sendPayload:json];
}

- (double)confidenceForRssi:(NSInteger)rssi distance:(double)distance
{
    double signal = ((double)rssi + 100.0) / 60.0;
    if (signal < 0.1) signal = 0.1;
    if (signal > 1.0) signal = 1.0;

    if (distance > 0.0)
    {
        double distanceFactor = 1.0 / MAX(1.0, distance);
        signal = (signal * 0.7) + (distanceFactor * 0.3);
    }

    if (signal < 0.1) signal = 0.1;
    if (signal > 1.0) signal = 1.0;
    return signal;
}

- (void)sendPayload:(NSString *)payload
{
    if (self.gameObjectName.length == 0 || self.payloadMethodName.length == 0)
    {
        return;
    }

    UnitySendMessage(self.gameObjectName.UTF8String, self.payloadMethodName.UTF8String, payload.UTF8String);
}

- (void)sendStatus:(NSString *)status
{
    if (self.gameObjectName.length == 0 || self.statusMethodName.length == 0)
    {
        return;
    }

    UnitySendMessage(self.gameObjectName.UTF8String, self.statusMethodName.UTF8String, status.UTF8String);
}

- (void)sendHeading:(NSString *)headingPayload
{
    if (self.gameObjectName.length == 0 || self.headingMethodName.length == 0)
    {
        return;
    }

    UnitySendMessage(self.gameObjectName.UTF8String, self.headingMethodName.UTF8String, headingPayload.UTF8String);
}

@end

extern "C" void _LabSafetyIBeacon_Start(const char *uuid, const char *gameObjectName, const char *payloadMethod, const char *statusMethod, const char *headingMethod)
{
    NSString *uuidString = uuid != NULL ? [NSString stringWithUTF8String:uuid] : @"";
    NSString *objectName = gameObjectName != NULL ? [NSString stringWithUTF8String:gameObjectName] : @"";
    NSString *payloadName = payloadMethod != NULL ? [NSString stringWithUTF8String:payloadMethod] : @"";
    NSString *statusName = statusMethod != NULL ? [NSString stringWithUTF8String:statusMethod] : @"";
    NSString *headingName = headingMethod != NULL ? [NSString stringWithUTF8String:headingMethod] : @"";
    [[LabSafetyIBeaconScanner shared] startWithUUID:uuidString gameObject:objectName payloadMethod:payloadName statusMethod:statusName headingMethod:headingName];
}

extern "C" void _LabSafetyIBeacon_Stop()
{
    [[LabSafetyIBeaconScanner shared] stop];
}

#pragma clang diagnostic pop
