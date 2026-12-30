using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CoreGraphics;
using Foundation;
using Triforge.Launcher.Model;
using Triforge.Launcher.Shell;
using UIKit;
using UniformTypeIdentifiers;
using WebKit;

namespace Triforge.Ios;

/// <summary>
/// The launcher: the computers' own page and model, in a WKWebView, as Android shows it in its web view. The page's
/// messages come through window.external as on a computer, made here from a script message handler.
/// </summary>
internal sealed class LauncherController : UIViewController, ILauncherWindow, IWKScriptMessageHandler, IWKNavigationDelegate
{
    private const string kHandler = "triforge";
    private WKWebView _web;
    private Bridge _bridge;
    private string _page;
    private readonly Dictionary<string, string> _saving = new();

    private static UIColor Page => UIColor.FromRGB(0x21, 0x19, 0x0f);   // (the page's own background)

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        View.BackgroundColor = Page;
        GameSystem.Current = new IosGameSystem();
        ProgramUpdate.AfterStart();
        ProfileStore.Load();
        Library.FirstTime();
        _bridge = new Bridge(this);

        var config = new WKWebViewConfiguration();
        config.UserContentController.AddScriptMessageHandler(this, kHandler);
        config.AllowsInlineMediaPlayback = true;
        config.MediaTypesRequiringUserActionForPlayback = WKAudiovisualMediaTypes.None;
        _web = new WKWebView(View.Bounds, config)
        {
            AutoresizingMask = UIViewAutoresizing.FlexibleDimensions,
            Opaque = false,
            BackgroundColor = Page,
            NavigationDelegate = this,
        };
        _web.ScrollView.BackgroundColor = Page;
        _web.ScrollView.ContentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentBehavior.Never;
        View.AddSubview(_web);

        const string bridge = "<script>Object.defineProperty(window,'external',{value:{sendMessage:m=>{window.webkit.messageHandlers." + kHandler
                              + ".postMessage(String(m))},receiveMessage:f=>{window.__receive=f}}})</script>";
        _page = Assets.Page(phone: true)
            .Replace("<meta charset=\"utf-8\">", "<meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1, viewport-fit=cover\">" + bridge);
        _web.LoadHtmlString(_page, new NSUrl("https://launcher.triforge.invalid/"));
    }

    public override bool PrefersStatusBarHidden() => true;

    // The notch and the home bar: the page stays beside them, but goes on under the bar at the bottom (its own bar there
    // makes room for it, --sb).
    public override void ViewDidLayoutSubviews()
    {
        base.ViewDidLayoutSubviews();
        if (_web == null)
            return;
        var rect = View.SafeAreaLayoutGuide.LayoutFrame;
        var bounds = View.Bounds;
        if (rect.Width < 1 || rect.Height < 1)
            return;
        // Keep the page behind the home indicator. CSS reserves that inset for controls.
        var frame = new CGRect(rect.X, rect.Y, rect.Width, bounds.Height - rect.Y);
        if (!_web.Frame.Equals(frame))
            _web.Frame = frame;
        var bottom = View.SafeAreaInsets.Bottom;
        if (_room.Length == 0 || bottom != _lastBottom)
        {
            _lastBottom = bottom;
            Room(bottom);
        }
    }

    public override void ViewSafeAreaInsetsDidChange()
    {
        base.ViewSafeAreaInsetsDidChange();
        View.SetNeedsLayout();
    }

    private nfloat _lastBottom;
    private string _room = "";

    private void Room(nfloat bottom)
    {
        _room = string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"document.documentElement.style.setProperty('--sb','{(double)bottom:0.#}px');");
        _web?.EvaluateJavaScript(_room, null);
    }

    [Export("webView:didFinishNavigation:")]
    public void DidFinishNavigation(WKWebView webView, WKNavigation navigation) => webView.EvaluateJavaScript(_room, null);

    // The page never goes anywhere else: a link is the bridge's work (open.url).
    [Export("webView:decidePolicyForNavigationAction:decisionHandler:")]
    public void DecidePolicy(WKWebView webView, WKNavigationAction navigationAction, Action<WKNavigationActionPolicy> decisionHandler) =>
        decisionHandler(navigationAction.NavigationType == WKNavigationType.Other && navigationAction.TargetFrame?.MainFrame == true
                        && navigationAction.Request.Url?.Host == "launcher.triforge.invalid"
            ? WKNavigationActionPolicy.Allow : WKNavigationActionPolicy.Cancel);

    // The page's process went away (little memory left): the page is loaded again.
    [Export("webViewWebContentProcessDidTerminate:")]
    public void ContentProcessDidTerminate(WKWebView webView) => webView.LoadHtmlString(_page, new NSUrl("https://launcher.triforge.invalid/"));

    // ---------------------------------------------------------------- the page's messages

    public void DidReceiveScriptMessage(WKUserContentController userContentController, WKScriptMessage message)
    {
        if (message.Name == kHandler && message.Body is NSString text)
            _bridge.Receive(this, text.ToString());
    }

    public void Send(string json) => BeginInvokeOnMainThread(() =>
        _web.EvaluateJavaScript("window.__receive&&window.__receive(" + JsonSerializer.Serialize(json) + ")", null));

    // ---------------------------------------------------------------- the window: the whole screen, the system's own

    public void Move(int dx, int dy) { }
    public void Grow(int dw, int dh) { }
    public void ToggleMaximized() { }
    public void Minimize() { }
    public void Restore() { }
    public void Close() { }

    // ---------------------------------------------------------------- the files

    // The system's own screen to choose files: copies of them, in the app's cache. Waited for on the bridge's thread.
    public string[] OpenFiles(string title, bool several, params (string Name, string[] Patterns)[] kinds)
    {
        var done = new TaskCompletionSource<NSUrl[]>();
        BeginInvokeOnMainThread(() =>
        {
            var picker = new UIDocumentPickerViewController(new[] { UTTypes.Item }, true) { AllowsMultipleSelection = several };
            picker.DidPickDocumentAtUrls += (_, e) => done.TrySetResult(e.Urls);
            picker.WasCancelled += (_, _) => done.TrySetResult(null);
            Top().PresentViewController(picker, true, null);
        });
        var chosen = done.Task.Result;
        if (chosen == null || chosen.Length == 0)
            return null;
        string folder = Path.Combine(Path.GetTempPath(), "chosen");
        if (Directory.Exists(folder))
            Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        var patterns = kinds.SelectMany(k => k.Patterns).Select(p => p.TrimStart('*')).ToArray();
        var files = new List<string>();
        foreach (var url in chosen)
        {
            string name = Path.GetFileName(url.Path ?? "file");
            if (patterns.Length > 0 && !patterns.Any(p => p == "." || name.EndsWith(p, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"This is not the kind of file asked for ({string.Join(", ", patterns)}).");
            string file = Path.Combine(folder, name);
            bool open = url.StartAccessingSecurityScopedResource();
            try { File.Copy(url.Path!, file, true); }
            finally { if (open) url.StopAccessingSecurityScopedResource(); }
            files.Add(file);
        }
        return files.ToArray();
    }

    // A new file: written in the app's cache first, then given to the system's screen to keep it where the player wants.
    public string SaveFile(string title, string name, params (string Name, string[] Patterns)[] kinds)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        string folder = Path.Combine(Path.GetTempPath(), "saved");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, name);
        lock (_saving)
            _saving[file] = name;
        return file;
    }

    public void Saved(string file)
    {
        lock (_saving)
            if (!_saving.Remove(file))
                return;
        var done = new TaskCompletionSource<bool>();
        BeginInvokeOnMainThread(() =>
        {
            var picker = new UIDocumentPickerViewController(new[] { NSUrl.FromFilename(file) }, true);
            picker.DidPickDocumentAtUrls += (_, _) => done.TrySetResult(true);
            picker.WasCancelled += (_, _) => done.TrySetResult(false);
            Top().PresentViewController(picker, true, null);
        });
        done.Task.Wait();
        try { File.Delete(file); }
        catch (IOException) { }
    }

    private UIViewController Top()
    {
        UIViewController top = this;
        while (top.PresentedViewController != null)
            top = top.PresentedViewController;
        return top;
    }
}
