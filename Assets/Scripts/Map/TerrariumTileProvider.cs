using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

public class TerrariumTileProvider : MonoBehaviour
{
    [Header("Terrarium Source")]
    public string urlPattern = "https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png";

    [Header("Caching")]
    public bool useDiskCache = true;

    [Tooltip("Max tiles cached in RAM (pixels). 0 = unlimited (not recommended).")]
    public int maxMemoryTiles = 128;

    private readonly Dictionary<TileId, Color32[]> memPixels = new();
    private readonly LinkedList<TileId> lru = new();

    private string CacheRoot => Path.Combine(Application.persistentDataPath, "elevcache_png");

    public void RequestPixels(int z, int x, int y, Action<Color32[]> onReady, Action<string> onError = null)
    {
        StartCoroutine(RequestPixelsCoroutine(z, x, y, onReady, onError));
    }

    private IEnumerator RequestPixelsCoroutine(int z, int x, int y, Action<Color32[]> onReady, Action<string> onError)
    {
        var id = new TileId(z, x, y);

        // RAM cache
        if (memPixels.TryGetValue(id, out var pix) && pix != null)
        {
            TouchLRU(id);
            onReady?.Invoke(pix);
            yield break;
        }

        // Disk cache (PNG bytes)
        byte[] pngBytes = null;
        if (useDiskCache)
        {
            string path = GetDiskPath(id);
            if (File.Exists(path))
            {
                try { pngBytes = File.ReadAllBytes(path); }
                catch (Exception e) { onError?.Invoke($"Disk read failed: {e.Message}"); }
            }
        }

        // Download if needed
        if (pngBytes == null)
        {
            string url = urlPattern
                .Replace("{z}", z.ToString())
                .Replace("{x}", x.ToString())
                .Replace("{y}", y.ToString());

            using var req = UnityWebRequest.Get(url); // raw PNG bytes
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke($"Download failed ({z}/{x}/{y}): {req.error}");
                yield break;
            }

            pngBytes = req.downloadHandler.data;
            if (pngBytes == null || pngBytes.Length == 0)
            {
                onError?.Invoke($"Empty PNG bytes ({z}/{x}/{y})");
                yield break;
            }

            if (useDiskCache)
            {
                try
                {
                    string path = GetDiskPath(id);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, pngBytes); // save raw PNG
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Disk cache write failed: {e.Message}");
                }
            }
        }

        // Decode PNG -> pixels
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        bool ok = tex.LoadImage(pngBytes, markNonReadable: false);
        if (!ok)
        {
            Destroy(tex);
            onError?.Invoke($"LoadImage failed ({z}/{x}/{y})");
            yield break;
        }

        Color32[] pixels = tex.GetPixels32();
        Destroy(tex);

        if (pixels == null || pixels.Length != 256 * 256)
        {
            onError?.Invoke($"Unexpected pixel count ({z}/{x}/{y}): {pixels?.Length}");
            yield break;
        }

        PutInCache(id, pixels);
        onReady?.Invoke(pixels);
    }

    private void PutInCache(TileId id, Color32[] pixels)
    {
        memPixels[id] = pixels;
        TouchLRU(id);

        if (maxMemoryTiles > 0)
        {
            while (lru.Count > maxMemoryTiles)
            {
                var oldest = lru.Last.Value;
                lru.RemoveLast();
                memPixels.Remove(oldest);
            }
        }
    }

    private void TouchLRU(TileId id)
    {
        var node = lru.Find(id);
        if (node != null) lru.Remove(node);
        lru.AddFirst(id);
    }

    private string GetDiskPath(TileId id)
    {
        return Path.Combine(CacheRoot, id.z.ToString(), id.x.ToString(), $"{id.y}.png");
    }

    [Serializable]
    public struct TileId : IEquatable<TileId>
    {
        public int z, x, y;
        public TileId(int z, int x, int y) { this.z = z; this.x = x; this.y = y; }

        public bool Equals(TileId other) => z == other.z && x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is TileId other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = z;
                h = (h * 397) ^ x;
                h = (h * 397) ^ y;
                return h;
            }
        }
    }
}
