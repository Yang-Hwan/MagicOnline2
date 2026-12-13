#import <Foundation/Foundation.h>
#import <Security/Security.h>

extern "C" int MagicVault(const char *key, const char *value, unsigned char *buffer, int size) {
    @autoreleasepool {
        NSMutableDictionary *q = [@{(__bridge id)kSecClass:(__bridge id)kSecClassGenericPassword,
            (__bridge id)kSecAttrService:[[NSBundle mainBundle] bundleIdentifier],
            (__bridge id)kSecAttrAccount:[NSString stringWithUTF8String:key]} mutableCopy];
        if (value == nullptr) {
            q[(__bridge id)kSecReturnData] = @YES;
            CFTypeRef result = nullptr;
            OSStatus status = SecItemCopyMatching((__bridge CFDictionaryRef)q, &result);
            if (status == errSecItemNotFound) return 0;
            if (status != errSecSuccess) return -1;
            NSData *data = CFBridgingRelease(result);
            if (data.length > size) return -1;
            memcpy(buffer, data.bytes, data.length);
            return (int)data.length;
        }
        if (!*value) {
            OSStatus status = SecItemDelete((__bridge CFDictionaryRef)q);
            return status == errSecSuccess || status == errSecItemNotFound ? 0 : -1;
        }
        NSDictionary *fields = @{(__bridge id)kSecValueData:[NSData dataWithBytes:value length:strlen(value)],
            (__bridge id)kSecAttrAccessible:(__bridge id)kSecAttrAccessibleWhenUnlockedThisDeviceOnly};
        OSStatus status = SecItemUpdate((__bridge CFDictionaryRef)q, (__bridge CFDictionaryRef)fields);
        if (status == errSecItemNotFound) {
            [q addEntriesFromDictionary:fields];
            status = SecItemAdd((__bridge CFDictionaryRef)q, nullptr);
        }
        return status == errSecSuccess ? 0 : -1;
    }
}
