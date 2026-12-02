#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <stdlib.h>
#import <dlfcn.h>
#import <objc/message.h>
#include <atomic>

// AdServices and StoreKit are opened at run time, so the game does not need to link them
// and older iOS versions skip the call.
static void AdTrackOpenFramework(const char* path) {
    dlopen(path, RTLD_LAZY);
}

static NSString* AdTrackToken = nil;
// 0 is not started, 1 is running, 2 is finished.
static std::atomic<int> AdTrackTokenState(0);

static char* AdTrackCopyNSString(NSString* value) {
    if (value == nil) {
        return strdup("");
    }
    const char* utf = [value UTF8String];
    if (utf == NULL) {
        return strdup("");
    }
    return strdup(utf);
}

extern "C" {

void AdTrackFree(char* pointer) {
    if (pointer != NULL) {
        free(pointer);
    }
}

char* AdTrackCopyIdfv(void) {
    NSUUID* vendor = [[UIDevice currentDevice] identifierForVendor];
    if (vendor == nil) {
        return strdup("");
    }
    return AdTrackCopyNSString([vendor UUIDString]);
}

char* AdTrackCopyTimeZone(void) {
    return AdTrackCopyNSString([[NSTimeZone localTimeZone] name]);
}

// AdTrackStartAttributionToken reads AAAttribution.attributionToken() on a background queue. iOS 14.3 and later.
void AdTrackStartAttributionToken(void) {
    int expected = 0;
    if (!AdTrackTokenState.compare_exchange_strong(expected, 1)) {
        return;
    }
    dispatch_async(dispatch_get_global_queue(QOS_CLASS_UTILITY, 0), ^{
        NSString* token = nil;
        AdTrackOpenFramework("/System/Library/Frameworks/AdServices.framework/AdServices");
        Class cls = NSClassFromString(@"AAAttribution");
        SEL sel = NSSelectorFromString(@"attributionTokenWithError:");
        if (cls != nil && [cls respondsToSelector:sel]) {
            NSError* error = nil;
            NSString* (*call)(id, SEL, NSError**) = (NSString* (*)(id, SEL, NSError**))objc_msgSend;
            token = call(cls, sel, &error);
            if (error != nil) {
                token = nil;
            }
        }
        @synchronized ([NSUUID class]) {
            AdTrackToken = token;
        }
        AdTrackTokenState.store(2);
    });
}

int AdTrackAttributionTokenFinished(void) {
    return AdTrackTokenState.load() == 2 ? 1 : 0;
}

char* AdTrackCopyAttributionToken(void) {
    @synchronized ([NSUUID class]) {
        return AdTrackCopyNSString(AdTrackToken);
    }
}

static NSString* AdTrackCoarseValue(const char* coarse) {
    const char* symbol = "SKAdNetworkCoarseConversionValueLow";
    if (coarse != NULL && strcmp(coarse, "medium") == 0) {
        symbol = "SKAdNetworkCoarseConversionValueMedium";
    } else if (coarse != NULL && strcmp(coarse, "high") == 0) {
        symbol = "SKAdNetworkCoarseConversionValueHigh";
    }
    NSString* __unsafe_unretained* value = (NSString* __unsafe_unretained*)dlsym(RTLD_DEFAULT, symbol);
    return value == NULL ? nil : *value;
}

// AdTrackUpdateConversionValue updates the SKAdNetwork conversion value.
// iOS 16.1 and later send fine, coarse, and lockWindow. iOS 15.4 sends fine only. iOS 14 uses updateConversionValue.
void AdTrackUpdateConversionValue(int fine, const char* coarse, int lockWindow) {
    AdTrackOpenFramework("/System/Library/Frameworks/StoreKit.framework/StoreKit");
    Class cls = NSClassFromString(@"SKAdNetwork");
    if (cls == nil) {
        return;
    }
    SEL v4 = NSSelectorFromString(@"updatePostbackConversionValue:coarseValue:lockWindow:completionHandler:");
    NSString* coarseValue = AdTrackCoarseValue(coarse);
    if ([cls respondsToSelector:v4] && coarseValue != nil) {
        void (*call)(id, SEL, NSInteger, NSString*, BOOL, void (^)(NSError*)) =
            (void (*)(id, SEL, NSInteger, NSString*, BOOL, void (^)(NSError*)))objc_msgSend;
        call(cls, v4, (NSInteger)fine, coarseValue, lockWindow != 0 ? YES : NO, nil);
        return;
    }
    SEL v3 = NSSelectorFromString(@"updatePostbackConversionValue:completionHandler:");
    if ([cls respondsToSelector:v3]) {
        void (*call)(id, SEL, NSInteger, void (^)(NSError*)) = (void (*)(id, SEL, NSInteger, void (^)(NSError*)))objc_msgSend;
        call(cls, v3, (NSInteger)fine, nil);
        return;
    }
    SEL v2 = NSSelectorFromString(@"updateConversionValue:");
    if ([cls respondsToSelector:v2]) {
        void (*call)(id, SEL, NSInteger) = (void (*)(id, SEL, NSInteger))objc_msgSend;
        call(cls, v2, (NSInteger)fine);
    }
}

}
