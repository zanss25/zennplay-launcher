using Avalonia.Data.Converters;
using System;
using System.Globalization;
using zennplay_launcher.Services;

namespace zennplay_launcher.Converters
{
    public class BitmapAssetValueConverter : IValueConverter
    {
        public static readonly BitmapAssetValueConverter Instance = new();

        // parameter = lebar decode dalam piksel (opsional)
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not string path || string.IsNullOrWhiteSpace(path))
                return null;

            int decodeWidth = 0;
            if (parameter != null)
                int.TryParse(parameter.ToString(), out decodeWidth);

            return ImageCacheService.GetOrLoad(path, decodeWidth);
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
