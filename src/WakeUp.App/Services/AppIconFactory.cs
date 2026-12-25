using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace WakeUp.App.Services;

public static class AppIconFactory
{
    public static Icon CreateAlarmIcon()
    {
        using var bmp = new Bitmap(64, 64);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        // Dark rounded circle base
        using var bgBrush = new SolidBrush(Color.FromArgb(255, 13, 17, 23));
        using var accentPen = new Pen(Color.FromArgb(255, 29, 185, 84), 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var bellBrush = new SolidBrush(Color.FromArgb(255, 29, 185, 84));
        using var handPen = new Pen(Color.White, 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        // Top alarm bells
        g.FillEllipse(bellBrush, 8, 6, 16, 12);
        g.FillEllipse(bellBrush, 40, 6, 16, 12);

        // Clock body
        g.FillEllipse(bgBrush, 8, 12, 48, 46);
        g.DrawEllipse(accentPen, 8, 12, 48, 46);

        // Clock hands
        g.DrawLine(handPen, 32, 35, 32, 21);
        g.DrawLine(handPen, 32, 35, 43, 39);
        g.FillEllipse(bellBrush, 28, 31, 8, 8);

        var hIcon = bmp.GetHicon();
        using var temp = Icon.FromHandle(hIcon);
        var cloned = (Icon)temp.Clone();
        DestroyIcon(hIcon);
        return cloned;
    }

    public static Icon LoadAppOrFallbackIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (File.Exists(iconPath))
        {
            try { return new Icon(iconPath); } catch { }
        }
        return CreateAlarmIcon();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
