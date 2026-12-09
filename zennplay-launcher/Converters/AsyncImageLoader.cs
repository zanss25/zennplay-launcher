using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using System.Threading;
using System.Threading.Tasks;
using zennplay_launcher.Services;

namespace zennplay_launcher.Converters
{
    public static class AsyncImageLoader
    {
        public static readonly AttachedProperty<string?> SourcePathProperty =
            AvaloniaProperty.RegisterAttached<Image, string?>("SourcePath", typeof(AsyncImageLoader));

        public static readonly AttachedProperty<int> DecodeWidthProperty =
            AvaloniaProperty.RegisterAttached<Image, int>("DecodeWidth", typeof(AsyncImageLoader), 0);

        private static readonly AttachedProperty<long> RequestIdProperty =
            AvaloniaProperty.RegisterAttached<Image, long>("RequestId", typeof(AsyncImageLoader), 0L);

        private static long _nextRequestId;

        static AsyncImageLoader()
        {
            SourcePathProperty.Changed.AddClassHandler<Image>((img, _) => LoadImage(img));
            DecodeWidthProperty.Changed.AddClassHandler<Image>((img, _) => LoadImage(img));
        }

        public static void SetSourcePath(Image obj, string? value) => obj.SetValue(SourcePathProperty, value);
        public static string? GetSourcePath(Image obj) => obj.GetValue(SourcePathProperty);

        public static void SetDecodeWidth(Image obj, int value) => obj.SetValue(DecodeWidthProperty, value);
        public static int GetDecodeWidth(Image obj) => obj.GetValue(DecodeWidthProperty);

        private static void LoadImage(Image image)
        {
            var path = GetSourcePath(image);
            var decodeWidth = GetDecodeWidth(image);
            var requestId = Interlocked.Increment(ref _nextRequestId);
            image.SetValue(RequestIdProperty, requestId);

            if (string.IsNullOrWhiteSpace(path))
            {
                image.Source = null;
                return;
            }

            if (ImageCacheService.TryGetCached(path, decodeWidth, out var cached))
            {
                image.Source = cached;
                return;
            }

            image.Source = null;

            _ = Task.Run(() => ImageCacheService.GetOrLoad(path, decodeWidth))
                .ContinueWith(task =>
                {
                    if (task.IsFaulted || task.IsCanceled)
                        return;

                    var bitmap = task.Result;
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (image.GetValue(RequestIdProperty) == requestId)
                            image.Source = bitmap;
                    }, DispatcherPriority.Background);
                }, TaskScheduler.Default);
        }
    }
}
