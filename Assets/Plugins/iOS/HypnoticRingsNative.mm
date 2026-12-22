#import <AppTrackingTransparency/AppTrackingTransparency.h>
#import <UIKit/UIKit.h>

typedef void (*HRAnswered)(void);

static UIImpactFeedbackGenerator *hrImpact = nil;
static id hrActiveObserver = nil;

extern "C" void HRHapticImpact(float intensity)
{
    if (hrImpact == nil)
        hrImpact = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
    [hrImpact impactOccurredWithIntensity:intensity];
    [hrImpact prepare];
}

static void HRAskNow(HRAnswered answered)
{
    [ATTrackingManager requestTrackingAuthorizationWithCompletionHandler:^(ATTrackingManagerAuthorizationStatus status) {
        dispatch_async(dispatch_get_main_queue(), ^{ answered(); });
    }];
}

extern "C" void HRRequestTracking(HRAnswered answered)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        if (ATTrackingManager.trackingAuthorizationStatus != ATTrackingManagerAuthorizationStatusNotDetermined)
        {
            answered();
            return;
        }

        if (UIApplication.sharedApplication.applicationState == UIApplicationStateActive)
        {
            HRAskNow(answered);
            return;
        }

        hrActiveObserver = [NSNotificationCenter.defaultCenter
            addObserverForName:UIApplicationDidBecomeActiveNotification
                        object:nil
                         queue:NSOperationQueue.mainQueue
                    usingBlock:^(NSNotification *note) {
            [NSNotificationCenter.defaultCenter removeObserver:hrActiveObserver];
            hrActiveObserver = nil;
            HRAskNow(answered);
        }];
    });
}
