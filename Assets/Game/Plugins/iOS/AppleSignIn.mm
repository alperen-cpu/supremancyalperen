// Apple ile giriş: sistemin kendi penceresini açar, kimlik belgesini oyuna verir. Ad ve e-posta istenmez.
#import <AuthenticationServices/AuthenticationServices.h>
#import <UIKit/UIKit.h>

typedef void (*AppleDone)(const char* token, const char* code, int error);

@interface GameAppleSignIn : NSObject <ASAuthorizationControllerDelegate, ASAuthorizationControllerPresentationContextProviding>
@property (nonatomic) AppleDone done;
@property (nonatomic, strong) ASAuthorizationController* controller;
@end

static GameAppleSignIn* current;

@implementation GameAppleSignIn
- (ASPresentationAnchor)presentationAnchorForAuthorizationController:(ASAuthorizationController*)controller
{
    UIWindow* any = nil;
    for (UIScene* scene in UIApplication.sharedApplication.connectedScenes)
    {
        if (![scene isKindOfClass:UIWindowScene.class]) continue;
        for (UIWindow* window in ((UIWindowScene*)scene).windows)
        {
            if (window.isKeyWindow) return window;
            any = window;
        }
    }
    return any;
}

- (void)finish:(NSData*)token code:(NSData*)code error:(int)error
{
    AppleDone done = self.done;
    current = nil;
    NSString* text = token ? [[NSString alloc] initWithData:token encoding:NSUTF8StringEncoding] : nil;
    NSString* once = code ? [[NSString alloc] initWithData:code encoding:NSUTF8StringEncoding] : nil;
    done(text.UTF8String, once.UTF8String, text ? 0 : error);
}

- (void)authorizationController:(ASAuthorizationController*)controller didCompleteWithAuthorization:(ASAuthorization*)authorization
{
    ASAuthorizationAppleIDCredential* credential = [authorization.credential isKindOfClass:ASAuthorizationAppleIDCredential.class] ? (ASAuthorizationAppleIDCredential*)authorization.credential : nil;
    [self finish:credential.identityToken code:credential.authorizationCode error:-1];
}

- (void)authorizationController:(ASAuthorizationController*)controller didCompleteWithError:(NSError*)error
{
    [self finish:nil code:nil error:(int)error.code];
}
@end

extern "C" void GameAppleStart(AppleDone done)
{
    GameAppleSignIn* job = [GameAppleSignIn new];
    job.done = done;
    ASAuthorizationAppleIDRequest* request = [[ASAuthorizationAppleIDProvider new] createRequest];
    request.requestedScopes = @[];
    job.controller = [[ASAuthorizationController alloc] initWithAuthorizationRequests:@[request]];
    job.controller.delegate = job;
    job.controller.presentationContextProvider = job;
    current = job;
    [job.controller performRequests];
}

// Düğmedeki Apple işareti sistemin kendi simgesidir. Dönen bellek free ile bırakılır.
extern "C" int GameAppleLogo(int size, void** png)
{
    UIImage* symbol = [UIImage systemImageNamed:@"apple.logo" withConfiguration:[UIImageSymbolConfiguration configurationWithPointSize:size]];
    if (!symbol) return 0;
    UIGraphicsImageRendererFormat* format = [UIGraphicsImageRendererFormat preferredFormat];
    format.scale = 1;
    UIGraphicsImageRenderer* renderer = [[UIGraphicsImageRenderer alloc] initWithSize:symbol.size format:format];
    NSData* data = [renderer PNGDataWithActions:^(UIGraphicsImageRendererContext* context) {
        [[symbol imageWithTintColor:UIColor.blackColor renderingMode:UIImageRenderingModeAlwaysOriginal] drawAtPoint:CGPointZero];
    }];
    *png = malloc(data.length);
    memcpy(*png, data.bytes, data.length);
    return (int)data.length;
}

extern "C" void GameAppleFree(void* memory) { free(memory); }
