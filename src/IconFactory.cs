using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace MagnetPC
{
    public static class IconFactory
    {
        private const string EmbeddedIconResourceName = "MagnetPC.AppIcon.ico";

        public static Icon CreateTrayIcon(bool paused)
        {
            Icon embedded = TryCreateEmbeddedIcon(paused);
            if (embedded != null)
            {
                return embedded;
            }

            return CreateFallbackDrawnIcon(paused);
        }

        private static Icon TryCreateEmbeddedIcon(bool paused)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream(EmbeddedIconResourceName))
                {
                    if (stream == null)
                    {
                        return null;
                    }

                    using (Icon baseIcon = new Icon(stream, 32, 32))
                    {
                        if (!paused)
                        {
                            return (Icon)baseIcon.Clone();
                        }

                        return CreateDimmedGrayscaleIcon(baseIcon);
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static Icon CreateDimmedGrayscaleIcon(Icon source)
        {
            using (Bitmap srcBmp = source.ToBitmap())
            using (Bitmap dstBmp = new Bitmap(srcBmp.Width, srcBmp.Height, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(dstBmp))
            using (ImageAttributes attrs = new ImageAttributes())
            {
                ColorMatrix matrix = new ColorMatrix(new float[][]
                {
                    new float[] { 0.24f, 0.24f, 0.24f, 0.0f, 0.0f },
                    new float[] { 0.47f, 0.47f, 0.47f, 0.0f, 0.0f },
                    new float[] { 0.09f, 0.09f, 0.09f, 0.0f, 0.0f },
                    new float[] { 0.0f,  0.0f,  0.0f,  0.75f, 0.0f },
                    new float[] { 0.0f,  0.0f,  0.0f,  0.0f, 1.0f }
                });
                attrs.SetColorMatrix(matrix);

                g.DrawImage(
                    srcBmp,
                    new Rectangle(0, 0, dstBmp.Width, dstBmp.Height),
                    0,
                    0,
                    srcBmp.Width,
                    srcBmp.Height,
                    GraphicsUnit.Pixel,
                    attrs);

                IntPtr hIcon = dstBmp.GetHicon();
                try
                {
                    using (Icon raw = Icon.FromHandle(hIcon))
                    {
                        return (Icon)raw.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        private static Icon CreateFallbackDrawnIcon(bool paused)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color bgColor = paused ? Color.FromArgb(72, 78, 88) : Color.FromArgb(24, 34, 52);
                Color borderColor = paused ? Color.FromArgb(128, 134, 144) : Color.FromArgb(74, 144, 226);
                Color primaryPane = paused ? Color.FromArgb(150, 156, 166) : Color.FromArgb(64, 169, 255);
                Color secondaryPane = paused ? Color.FromArgb(115, 120, 130) : Color.FromArgb(140, 210, 255);

                using (GraphicsPath bgPath = CreateRoundedRect(1, 1, 29, 29, 6))
                using (SolidBrush bgBrush = new SolidBrush(bgColor))
                using (Pen borderPen = new Pen(borderColor, 1.8f))
                {
                    g.FillPath(bgBrush, bgPath);
                    g.DrawPath(borderPen, bgPath);
                }

                using (GraphicsPath leftPane = CreateRoundedRect(5, 6, 10, 20, 2))
                using (GraphicsPath topRightPane = CreateRoundedRect(17, 6, 10, 9, 2))
                using (GraphicsPath bottomRightPane = CreateRoundedRect(17, 17, 10, 9, 2))
                using (SolidBrush leftBrush = new SolidBrush(primaryPane))
                using (SolidBrush rightBrush = new SolidBrush(secondaryPane))
                {
                    g.FillPath(leftBrush, leftPane);
                    g.FillPath(rightBrush, topRightPane);
                    g.FillPath(rightBrush, bottomRightPane);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon raw = Icon.FromHandle(hIcon))
                    {
                        return (Icon)raw.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        private static GraphicsPath CreateRoundedRect(int x, int y, int width, int height, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + width - d, y, d, d, 270, 90);
            path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
            path.AddArc(x, y + height - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
