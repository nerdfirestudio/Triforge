using System;
using Foundation;
using Triforge.Droid;
using Triforge.Host;
using UIKit;

namespace Triforge.Ios;

/// <summary>
/// The game, played: MonoGame's own window over the launcher's. Its arguments are the program's (--profile, --assets), from
/// the launcher. The game's code expects a fresh process for each game (on Android it gets one): here the app closes when
/// the game ends, and the next start opens the launcher again.
/// </summary>
internal static partial class GameStart
{
    private static TriforgeEngine s_engine;

    public static void Run(string[] args)
    {
        if (s_engine != null)
            return;
        try
        {
            Triforge.LaunchArgs.Use(args);
            ProgramRun.Read(args);
            CrashReport.Device = UIDevice.CurrentDevice.Model + " " + Machine();
            DeviceInfo.Chip = Machine();
            CrashReport.Watch();
            if (!ZeldaGame.GameFolders.Chosen || !System.IO.File.Exists(ZeldaGame.GameFolders.AssetsFile))
                return;
            TriforgeEngine.Ended = () => UIApplication.SharedApplication.BeginInvokeOnMainThread(() => Environment.Exit(0));
            s_engine = new TriforgeEngine();
            s_engine.Content = new EsContent(s_engine.Services, s_engine.Content.RootDirectory);
            Presentation.Hd.ShaderFx.Prepared = EsContent.ForPhones;   // (the mods' shaders too)
            ConnectWindow();
            Fingers();
            s_engine.Run();
            UIApplication.SharedApplication.IdleTimerDisabled = true;
        }
        catch (Exception ex)
        {
            IosApp.Note(ex);
            CrashReport.Write(ex);
            Environment.Exit(1);
        }
    }

    public static void SaveNow()
    {
        try { s_engine?.SaveNow(); }
        catch (Exception ex) { IosApp.Note(ex); }
    }

    // What the buttons on the screen need from the system: how big a finger is, the notch kept clear, the taps felt.
    private static void Fingers()
    {
        Presentation.Input.TouchPad.Density = (float)s_surface.Layer.ContentsScale;
        var tap = new UIImpactFeedbackGenerator(UIImpactFeedbackStyle.Light);
        Presentation.Input.TouchPad.Pressed += () =>
        {
            if (Engine.Settings.SettingsStore.General.Touch.Vibration)
                UIApplication.SharedApplication.BeginInvokeOnMainThread(tap.ImpactOccurred);
        };
        Presentation.Input.Clipboard.Phone = () => UIPasteboard.General.String ?? "";
        Presentation.Input.Clipboard.PhoneSet = text => UIApplication.SharedApplication.BeginInvokeOnMainThread(() => UIPasteboard.General.String = text);
        Presentation.Input.WebPages.Phone = address => UIApplication.SharedApplication.BeginInvokeOnMainThread(() =>
        {
            var url = NSUrl.FromString(address);
            if (url != null)
                UIApplication.SharedApplication.OpenUrl(url, new UIApplicationOpenUrlOptions(), null);
        });
    }

    private static string Machine() => UIDevice.CurrentDevice.SystemName + " " + UIDevice.CurrentDevice.SystemVersion;
}
