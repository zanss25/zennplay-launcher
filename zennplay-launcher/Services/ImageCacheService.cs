using Avalonia.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;

namespace zennplay_launcher.Services
{
    public static class ImageCacheService
    {
        private readonly record struct CacheKey(string Path, int DecodeWidth);

        private sealed class CacheEntry
        {
            public required long LastWriteTicks { get; init; }
            public required Bitmap Bitmap { get; init; }
            public LinkedListNode<CacheKey>? LruNode { get; set; }
        }

        private const int MaxStrongEntries = 250;

        private static readonly object SyncRoot = new();
        private static readonly Dictionary<CacheKey, CacheEntry> StrongCache = new();
        private static readonly LinkedList<CacheKey> LruOrder = new();
        private static readonly Dictionary<CacheKey, (long LastWriteTicks, WeakReference<Bitmap> Ref)> WeakCache = new();

        public static bool TryGetCached(string? path, int decodeWidth, out Bitmap? bitmap)
        {
            bitmap = null;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return false;

            long ticks;
            try
            {
                ticks = File.GetLastWriteTimeUtc(path).Ticks;
            }
            catch
            {
                return false;
            }

            var key = new CacheKey(path, decodeWidth);

            lock (SyncRoot)
            {
                if (StrongCache.TryGetValue(key, out var entry))
                {
                    if (entry.LastWriteTicks == ticks)
                    {
                        TouchLru(entry);
                        bitmap = entry.Bitmap;
                        return true;
                    }

                    RemoveStrong(key, entry);
                }

                if (WeakCache.TryGetValue(key, out var weak))
                {
                    if (weak.LastWriteTicks == ticks && weak.Ref.TryGetTarget(out var weakBitmap))
                    {
                        AddStrong(key, ticks, weakBitmap);
                        bitmap = weakBitmap;
                        return true;
                    }

                    WeakCache.Remove(key);
                }
            }

            return false;
        }

        public static Bitmap? GetOrLoad(string? path, int decodeWidth)
        {
            if (TryGetCached(path, decodeWidth, out var cached))
                return cached;

            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;

            long ticks;
            Bitmap decoded;
            try
            {
                ticks = File.GetLastWriteTimeUtc(path).Ticks;
                using var stream = File.OpenRead(path);
                decoded = decodeWidth > 0
                    ? Bitmap.DecodeToWidth(stream, decodeWidth)
                    : new Bitmap(stream);
            }
            catch
            {
                return null;
            }

            var key = new CacheKey(path, decodeWidth);
            lock (SyncRoot)
            {
                if (StrongCache.TryGetValue(key, out var existing) && existing.LastWriteTicks == ticks)
                {
                    TouchLru(existing);
                    decoded.Dispose();
                    return existing.Bitmap;
                }

                AddStrong(key, ticks, decoded);
                return decoded;
            }
        }

        private static void TouchLru(CacheEntry entry)
        {
            if (entry.LruNode == null) return;
            LruOrder.Remove(entry.LruNode);
            LruOrder.AddFirst(entry.LruNode);
        }

        private static void AddStrong(CacheKey key, long ticks, Bitmap bitmap)
        {
            if (StrongCache.TryGetValue(key, out var oldEntry))
                RemoveStrong(key, oldEntry);

            var node = LruOrder.AddFirst(key);
            StrongCache[key] = new CacheEntry
            {
                LastWriteTicks = ticks,
                Bitmap = bitmap,
                LruNode = node
            };
            WeakCache[key] = (ticks, new WeakReference<Bitmap>(bitmap));

            while (StrongCache.Count > MaxStrongEntries && LruOrder.Last != null)
            {
                var evictKey = LruOrder.Last.Value;
                if (StrongCache.TryGetValue(evictKey, out var evictEntry))
                    RemoveStrong(evictKey, evictEntry);
                else
                    LruOrder.RemoveLast();
            }
        }

        private static void RemoveStrong(CacheKey key, CacheEntry entry)
        {
            if (entry.LruNode != null)
            {
                LruOrder.Remove(entry.LruNode);
                entry.LruNode = null;
            }

            StrongCache.Remove(key);
        }
    }
}
