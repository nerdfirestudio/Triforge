using System;
using Foundation;
using UIKit;

namespace Triforge.Ios;

/// <summary>The app: the launcher's page first; the game, when the page plays it (<see cref="GameStart"/>).</summary>
[Register("AppDelegate")]
public sealed class AppDelegate : UIApplicationDelegate
{
    static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));

    public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
    {
        try
        {
            IosApp.Prepare();
        }
        catch (Exception ex)
        {
            IosApp.Note(ex);
            throw;
        }
        return true;
    }
}
