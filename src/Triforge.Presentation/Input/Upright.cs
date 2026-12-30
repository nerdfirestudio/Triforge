using System;
using Microsoft.Xna.Framework;

namespace Triforge.Presentation.Input;

/// <summary>
/// A phone held upright: the game's picture along the top of the screen, the touch buttons along its foot, and between them
/// the room of the panel (Host.SidePanel: the hearts, the counters, the items, the map).
/// </summary>
internal static class Upright
{
    /// <summary>The window is a touch screen held upright (a square one, a console's second screen, is not).</summary>
    public static bool Is(int width, int height) => TouchPad.Exists && width > 0 && height >= width * (OperatingSystem.IsIOS() ? 1.14f : 1.3f);

    /// <summary>The parts of the window: the picture's (as wide as the screen, its shape kept) and the panel's, down to the buttons.</summary>
    public static (Rectangle Picture, Rectangle Panel) Parts(int width, int height, int gameWidth, int gameHeight)
    {
        var safe = TouchPad.Safe;
        int top = safe.Top;
        foreach (var hole in TouchPad.Holes)
            if (hole.Bottom < height / 8)
                top = Math.Max(top, hole.Bottom);
        width = Math.Max(1, width - safe.Left - safe.Right);
        int foot = height - safe.Bottom - (TouchPad.ShownInGame ? TouchPad.UprightHeight(width) : 0);
        if (OperatingSystem.IsIOS())
            foot = Math.Max(top + 1, foot);
        int high = Math.Min(width * gameHeight / Math.Max(1, gameWidth), foot - top);
        return (new Rectangle(safe.Left, top, width, high),
                new Rectangle(safe.Left, top + high, width, foot - top - high));
    }
}
