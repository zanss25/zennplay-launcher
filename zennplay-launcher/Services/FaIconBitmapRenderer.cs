using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Globalization;
using zennplay_launcher.Models;

namespace zennplay_launcher.Services
{
    public static class FaIconBitmapRenderer
    {
        private readonly record struct CacheKey(string IconKey, int Size, Color Color);

        private static readonly Dictionary<CacheKey, Bitmap> Cache = new();
        private static readonly object SyncRoot = new();

        public static Bitmap? Render(string? iconKey, int size = 32, Color? color = null)
        {
            var resolved = AppIconRegistry.Resolve(iconKey);
            var targetColor = color ?? ResolveDefaultColor();
            var key = new CacheKey(resolved.Key, size, targetColor);

            lock (SyncRoot)
            {
                if (Cache.TryGetValue(key, out var cached))
                    return cached;
            }

            try
            {
                var fontFamily = ResolveFontFamily(resolved.Style);
                if (fontFamily == null)
                    return null;

                var brush = new SolidColorBrush(targetColor);
                var formatted = new FormattedText(
                    resolved.Glyph,
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface(fontFamily),
                    size * 0.72,
                    brush);

                var rtb = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
                using (var ctx = rtb.CreateDrawingContext())
                {
                    double x = (size - formatted.Width) / 2.0;
                    double y = (size - formatted.Height) / 2.0;
                    ctx.DrawText(formatted, new Point(x, y));
                }

                lock (SyncRoot)
                {
                    Cache[key] = rtb;
                }
                return rtb;
            }
            catch
            {
                return null;
            }
        }

        private static FontFamily? ResolveFontFamily(FaFontStyle style)
        {
            string fontKey = style switch
            {
                FaFontStyle.Regular => "FontAwesomeRegular",
                FaFontStyle.Brands => "FontAwesomeBrands",
                _ => "FontAwesomeSolid"
            };

            if (Application.Current != null &&
                Application.Current.TryGetResource(fontKey, Application.Current.ActualThemeVariant, out var res) &&
                res is FontFamily ff)
            {
                return ff;
            }

            return null;
        }

        private static Color ResolveDefaultColor()
        {
            if (Application.Current != null &&
                Application.Current.TryGetResource("TextCommonBrush", Application.Current.ActualThemeVariant, out var res) &&
                res is ISolidColorBrush solid)
            {
                return solid.Color;
            }

            return Colors.White;
        }
    }
}
