#import <Foundation/Foundation.h>
#include <limits.h>
extern "C" int AnnouncementBuildVersion() {
    NSString *value = [[NSBundle mainBundle] objectForInfoDictionaryKey:@"CFBundleVersion"];
    if (![value isKindOfClass:[NSString class]] || !value.length || [value rangeOfCharacterFromSet:[[NSCharacterSet characterSetWithCharactersInString:@"0123456789"] invertedSet]].location != NSNotFound) return -1;
    long long number = value.longLongValue;
    return number >= 0 && number <= INT_MAX ? (int)number : -1;
}
