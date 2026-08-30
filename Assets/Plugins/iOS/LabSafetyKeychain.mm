#import <Foundation/Foundation.h>
#import <Security/Security.h>

static NSMutableDictionary *LabSafetyKeychainQuery(NSString *service, NSString *account)
{
    return [@{
        (__bridge id)kSecClass: (__bridge id)kSecClassGenericPassword,
        (__bridge id)kSecAttrService: service,
        (__bridge id)kSecAttrAccount: account
    } mutableCopy];
}

extern "C" bool _LabSafetyKeychainSet(const char *serviceValue, const char *accountValue, const char *value)
{
    NSString *service = [NSString stringWithUTF8String:serviceValue ?: ""];
    NSString *account = [NSString stringWithUTF8String:accountValue ?: ""];
    NSData *data = [[NSString stringWithUTF8String:value ?: ""] dataUsingEncoding:NSUTF8StringEncoding];
    NSMutableDictionary *query = LabSafetyKeychainQuery(service, account);
    SecItemDelete((__bridge CFDictionaryRef)query);
    query[(__bridge id)kSecValueData] = data;
    query[(__bridge id)kSecAttrAccessible] = (__bridge id)kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly;
    return SecItemAdd((__bridge CFDictionaryRef)query, nil) == errSecSuccess;
}

extern "C" const char *_LabSafetyKeychainGet(const char *serviceValue, const char *accountValue)
{
    NSString *service = [NSString stringWithUTF8String:serviceValue ?: ""];
    NSString *account = [NSString stringWithUTF8String:accountValue ?: ""];
    NSMutableDictionary *query = LabSafetyKeychainQuery(service, account);
    query[(__bridge id)kSecReturnData] = @YES;
    query[(__bridge id)kSecMatchLimit] = (__bridge id)kSecMatchLimitOne;
    CFTypeRef result = nil;
    if (SecItemCopyMatching((__bridge CFDictionaryRef)query, &result) != errSecSuccess || result == nil)
    {
        return nullptr;
    }
    NSData *data = CFBridgingRelease(result);
    NSString *value = [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding];
    return strdup(value.UTF8String ?: "");
}

extern "C" bool _LabSafetyKeychainDelete(const char *serviceValue, const char *accountValue)
{
    NSString *service = [NSString stringWithUTF8String:serviceValue ?: ""];
    NSString *account = [NSString stringWithUTF8String:accountValue ?: ""];
    OSStatus status = SecItemDelete((__bridge CFDictionaryRef)LabSafetyKeychainQuery(service, account));
    return status == errSecSuccess || status == errSecItemNotFound;
}

extern "C" void _LabSafetyKeychainFree(const char *value)
{
    if (value != nullptr)
    {
        free((void *)value);
    }
}
