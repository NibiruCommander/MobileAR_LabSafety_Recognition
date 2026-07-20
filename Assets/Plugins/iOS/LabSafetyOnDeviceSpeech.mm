#import <Foundation/Foundation.h>
#import <Speech/Speech.h>

extern "C" void UnitySendMessage(const char *obj, const char *method, const char *msg);

@interface LabSafetyOnDeviceSpeech : NSObject
@property(nonatomic, strong) SFSpeechRecognizer *recognizer;
@property(nonatomic, strong) SFSpeechRecognitionTask *task;
@property(nonatomic, copy) NSString *gameObjectName;
@property(nonatomic, assign) BOOL completed;
+ (instancetype)shared;
- (void)transcribePath:(NSString *)path language:(NSString *)language gameObject:(NSString *)gameObject;
- (void)cancel;
@end

@implementation LabSafetyOnDeviceSpeech

+ (instancetype)shared
{
    static LabSafetyOnDeviceSpeech *instance;
    static dispatch_once_t onceToken;
    dispatch_once(&onceToken, ^{
        instance = [LabSafetyOnDeviceSpeech new];
    });
    return instance;
}

- (void)sendMethod:(NSString *)method message:(NSString *)message
{
    NSString *target = self.gameObjectName ?: @"LocalSpeechTranscriptionClient";
    dispatch_async(dispatch_get_main_queue(), ^{
        UnitySendMessage(target.UTF8String, method.UTF8String, (message ?: @"").UTF8String);
    });
}

- (void)finishWithResult:(NSString *)result error:(NSString *)error
{
    if (self.completed)
    {
        return;
    }
    self.completed = YES;
    if (result.length > 0)
    {
        [self sendMethod:@"OnLabSafetyOnDeviceSpeechResult" message:result];
    }
    else
    {
        [self sendMethod:@"OnLabSafetyOnDeviceSpeechError" message:error ?: @"Speech recognition failed."];
    }
    self.task = nil;
    self.recognizer = nil;
}

- (void)transcribePath:(NSString *)path language:(NSString *)language gameObject:(NSString *)gameObject
{
    [self cancel];
    self.gameObjectName = gameObject;
    self.completed = NO;

    [SFSpeechRecognizer requestAuthorization:^(SFSpeechRecognizerAuthorizationStatus status) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (status != SFSpeechRecognizerAuthorizationStatusAuthorized)
            {
                [self finishWithResult:nil error:@"Speech recognition permission was not granted."];
                return;
            }

            NSLocale *locale = [[NSLocale alloc] initWithLocaleIdentifier:language.length > 0 ? language : @"zh-CN"];
            self.recognizer = [[SFSpeechRecognizer alloc] initWithLocale:locale];
            if (self.recognizer == nil || !self.recognizer.available)
            {
                [self finishWithResult:nil error:@"The selected speech language is unavailable on this device."];
                return;
            }
            if (@available(iOS 13.0, *))
            {
                if (!self.recognizer.supportsOnDeviceRecognition)
                {
                    [self finishWithResult:nil error:@"On-device speech recognition is unavailable for this language."];
                    return;
                }
            }
            else
            {
                [self finishWithResult:nil error:@"On-device speech recognition requires iOS 13 or later."];
                return;
            }

            NSURL *audioURL = [NSURL fileURLWithPath:path];
            SFSpeechURLRecognitionRequest *request = [[SFSpeechURLRecognitionRequest alloc] initWithURL:audioURL];
            request.shouldReportPartialResults = NO;
            if (@available(iOS 13.0, *))
            {
                request.requiresOnDeviceRecognition = YES;
            }

            self.task = [self.recognizer recognitionTaskWithRequest:request
                                                        resultHandler:^(SFSpeechRecognitionResult *result, NSError *error) {
                if (result.isFinal)
                {
                    [self finishWithResult:result.bestTranscription.formattedString error:nil];
                }
                else if (error != nil)
                {
                    [self finishWithResult:nil error:error.localizedDescription];
                }
            }];
        });
    }];
}

- (void)cancel
{
    [self.task cancel];
    self.task = nil;
    self.recognizer = nil;
    self.completed = YES;
}

@end

extern "C" void _LabSafetyTranscribeOnDevice(const char *wavPath, const char *language, const char *gameObjectName)
{
    NSString *path = wavPath ? [NSString stringWithUTF8String:wavPath] : @"";
    NSString *locale = language ? [NSString stringWithUTF8String:language] : @"zh-CN";
    NSString *target = gameObjectName ? [NSString stringWithUTF8String:gameObjectName] : @"LocalSpeechTranscriptionClient";
    dispatch_async(dispatch_get_main_queue(), ^{
        [[LabSafetyOnDeviceSpeech shared] transcribePath:path language:locale gameObject:target];
    });
}

extern "C" void _LabSafetyCancelOnDeviceSpeech()
{
    dispatch_async(dispatch_get_main_queue(), ^{
        [[LabSafetyOnDeviceSpeech shared] cancel];
    });
}
