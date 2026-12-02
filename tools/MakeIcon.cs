using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;

internal static class MakeIcon
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(System.IntPtr icon);

    private static void Main(string[] args)
    {
        using (var image = new Bitmap(32, 32))
        using (var g = Graphics.FromImage(image))
        using (var outline = new Pen(Color.FromArgb(49, 86, 135), 1.3f))
        using (var page = new LinearGradientBrush(new Rectangle(5, 2, 20, 27),
            Color.White, Color.FromArgb(185, 216, 251), LinearGradientMode.Vertical))
        using (var accent = new SolidBrush(Color.FromArgb(39, 108, 195)))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Point[] paper = { new Point(5, 2), new Point(18, 2), new Point(25, 9),
                new Point(25, 28), new Point(5, 28) };
            g.FillPolygon(page, paper);
            g.DrawPolygon(outline, paper);
            g.DrawLines(outline, new[] { new Point(18, 2), new Point(18, 9), new Point(25, 9) });
            g.FillEllipse(accent, 14, 14, 17, 17);
            using (var minus = new Pen(Color.White, 2.4f))
                g.DrawLine(minus, 18, 22.5f, 27, 22.5f);

            var handle = image.GetHicon();
            try
            {
                using (var icon = Icon.FromHandle(handle))
                using (var file = File.Create(args[0]))
                    icon.Save(file);
            }
            finally
            {
                DestroyIcon(handle);
            }
        }
    }
}
