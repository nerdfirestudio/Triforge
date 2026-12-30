using System;
using Foundation;
using UIKit;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input.Touch;
using Triforge.Presentation.Input;

namespace Triforge.Ios;

[Register("DuoSceneDelegate")]
public sealed class DuoSceneDelegate : UIWindowSceneDelegate
{
    public override UIWindow Window { get; set; }
    internal static UIWindow Launcher { get; private set; }

    public override void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions options)
    {
        if (scene is not UIWindowScene ws)
            return;
        try
        {
            // One session. Keep the page, its current profile and scroll position on reconnect.
            if (Launcher == null)
                Launcher = new UIWindow(ws) { RootViewController = new LauncherController() };
            else
                Launcher.WindowScene = ws;
            Window = Launcher;
            Window.MakeKeyAndVisible();
            GameStart.ConnectWindow();
        }
        catch (Exception ex)
        {
            IosApp.Note(ex);
            throw;
        }
    }

    public override void WillResignActive(UIScene scene) => GameStart.SaveNow();
    public override void DidEnterBackground(UIScene scene) => GameStart.SaveNow();
}

internal static partial class GameStart
{
    private static UIView s_surface;
    private static (int W, int H, int L, int T, int R, int B, float Scale) s_geometry;
    private static (int W, int H) s_client;

    public static void ConnectWindow()
    {
        if (s_engine == null)
            return;
        var host = DuoSceneDelegate.Launcher;
        var game = (UIWindow)s_engine.Services.GetService(typeof(UIWindow));
        var controller = (UIViewController)s_engine.Services.GetService(typeof(UIViewController));
        // MonoGame owns a second UIWindow. Adopt it into the launcher's scene before Run.
        game.WindowScene = host.WindowScene;
        game.Frame = host.Frame;
        s_surface = controller.View;
        s_surface.AutoresizingMask = UIViewAutoresizing.FlexibleDimensions;
        s_surface.Frame = game.Bounds;
        game.RootViewController = controller;
        s_geometry = default;
        s_client = default;
        if (!game.Hidden)
            game.MakeKeyAndVisible();
    }

    // Run on the UIKit display callback, after native layout and before input or drawing.
    public static void SyncLayout(GraphicsDevice device)
    {
        var view = s_surface;
        if (view == null || view.Window == null)
            return;
        var layer = view.Layer;
        var bounds = layer.Bounds;
        double scale = (double)layer.ContentsScale;
        int width = (int)Math.Round((double)bounds.Width * scale);
        int height = (int)Math.Round((double)bounds.Height * scale);
        if (width < 2 || height < 2)
            return;

        // The iOS backend re-creates its framebuffer on layout, but may reorder the two
        // dimensions using a stale orientation. Use the actual drawable pixel order.
        var pp = device.PresentationParameters;
        var viewport = device.Viewport;
        if (pp.BackBufferWidth != width || pp.BackBufferHeight != height ||
            viewport.Width != width || viewport.Height != height ||
            s_geometry.W != width || s_geometry.H != height)
        {
            pp.BackBufferWidth = width;
            pp.BackBufferHeight = height;
            device.Viewport = new Viewport(0, 0, width, height);
            device.ScissorRectangle = new Rectangle(0, 0, width, height);
        }

        // iOS sends pixel coordinates. TouchPanel applies DisplaySize / ClientBounds,
        // so match the backend's reported pair even during an orientation transition.
        var client = s_engine.Window.ClientBounds;
        if (client.Width > 0 && client.Height > 0 &&
            (s_client != (client.Width, client.Height) ||
            TouchPanel.DisplayWidth != client.Width || TouchPanel.DisplayHeight != client.Height))
        {
            TouchPanel.DisplayWidth = client.Width;
            TouchPanel.DisplayHeight = client.Height;
            s_client = (client.Width, client.Height);
        }

        var safe = view.SafeAreaInsets;
        int left = (int)Math.Ceiling((double)safe.Left * scale);
        int right = (int)Math.Ceiling((double)safe.Right * scale);
        int top = (int)Math.Ceiling((double)safe.Top * scale);
        int bottom = (int)Math.Ceiling((double)safe.Bottom * scale);
        if (left + right >= width || top + bottom >= height)
            return;
        var next = (width, height, left, top, right, bottom, (float)scale);
        if (s_geometry == next)
            return;
        s_geometry = next;
        TouchPad.Density = (float)scale;
        TouchPad.SetSafeArea(left, top, right, bottom);
    }
}
