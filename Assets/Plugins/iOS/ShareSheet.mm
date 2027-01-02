#import <UIKit/UIKit.h>

extern UIViewController* UnityGetGLViewController();

// Opens the iPhone's share sheet. Called from Share.cs.
extern "C" void LastHavenShare(const char* text, const char* link)
{
    NSMutableArray* items = [NSMutableArray arrayWithObject:[NSString stringWithUTF8String:text ? text : ""]];
    NSString* address = [NSString stringWithUTF8String:link ? link : ""];
    NSURL* url = address.length > 0 ? [NSURL URLWithString:address] : nil;
    if (url != nil) [items addObject:url];

    UIViewController* controller = UnityGetGLViewController();
    UIActivityViewController* sheet = [[UIActivityViewController alloc] initWithActivityItems:items applicationActivities:nil];
    // An iPad shows the sheet as a bubble, and crashes if it is not told where to point it.
    sheet.popoverPresentationController.sourceView = controller.view;
    sheet.popoverPresentationController.sourceRect =
        CGRectMake(CGRectGetMidX(controller.view.bounds), CGRectGetMidY(controller.view.bounds), 0, 0);
    sheet.popoverPresentationController.permittedArrowDirections = 0;
    [controller presentViewController:sheet animated:YES completion:nil];
}
