using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace zennplay_launcher.Converters
{
    public class BitmapAssetValueConverter : IValueConverter
    {
        public static readonly BitmapAssetValueConverter Instance = new();

        // parameter = lebar decode dalam piksel (opsional)
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not string path || string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;

            int decodeWidth = 0;
            if (parameter != null)
                int.TryParse(parameter.ToString(), out decodeWidth);

            try
            {
                using var stream = File.OpenRead(path);
                return decodeWidth > 0
                    ? Bitmap.DecodeToWidth(stream, decodeWidth)
                    : new Bitmap(stream);
            }
            catch
            {
                return null;
            }
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
