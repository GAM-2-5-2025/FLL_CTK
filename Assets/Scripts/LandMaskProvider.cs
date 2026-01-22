using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

public class LandMaskProvider : MonoBehaviour
{
    [Header("Mask tile source")]
    [Tooltip("Example: https://YOUR_WORKER.workers.dev/{z}/{x}/{y}.png")]
    public string urlTemplate = "http://localhost:8000/{z}/{x}/{y}.png";

    [Header("Caching")]
    public bool enableDiskCache = true;
    public bool enableMemoryCache = true;

    [Tooltip("Max tiles kept in RAM (each tile is 256x256 bytes). 256 tiles ~ 16 MB.")]
    public int memoryCacheMaxTiles = 256;

    [Header("Diagnostics")]
    public bool logNon404Errors = true;

    public bool IsReady { get; private set; } = true;

    // RAM cache: key -> raw mask bytes (len 65536)
    private readonly Dictionary<string, byte[]> mem = new();
    private readonly LinkedList<string> lru = new();
    private readonly Dictionary<string, LinkedListNode<string>> lruNodes = new();

    // avoid duplicate downloads
    private readonly Dictionary<string, List<Action<byte[]>>> pending = new();

    private string CacheDir => Path.Combine(Application.persistentDataPath, "maskcache");

    private void Awake()
    {
        if (enableDiskCache)
            Directory.CreateDirectory(CacheDir);
    }

    /// <summary>
    /// Request raw mask bytes for a slippy tile. Bytes length must be 256*256, where non-zero = land.
    /// On 404 or missing tile, callback receives null (treated as water by ChunkManager).
    /// </summary>
    public void RequestMaskPixels(int z, int x, int y, Action<byte[]> onDone, Action<string> onError)
    {
        string key = $"{z}_{x}_{y}";
        string filePath = Path.Combine(CacheDir, $"{z}", $"{x}", $"{y}.bin");

        // 1) RAM cache
        if (enableMemoryCache && mem.TryGetValue(key, out var cached))
        {
            TouchLRU(key);
            onDone?.Invoke(cached);
            return;
        }

        // 2) Disk cache
        if (enableDiskCache && File.Exists(filePath))
        {
            try
            {
                var bytes = File.ReadAllBytes(filePath);
                if (bytes != null && bytes.Length == 256 * 256)
                {
                    PutMem(key, bytes);
                    onDone?.Invoke(bytes);
                    return;
                }
                // bad cache file -> delete
                File.Delete(filePath);
            }
            catch (Exception e)
            {
                if (logNon404Errors)
                    onError?.Invoke($"Disk cache read failed: {e.Message}");
            }
        }

        // 3) Deduplicate in-flight requests
        if (pending.TryGetValue(key, out var waiters))
        {
            waiters.Add(onDone);
            return;
        }
        pending[key] = new List<Action<byte[]>>() { onDone };

        // 4) Download
        StartCoroutine(DownloadMaskTile(z, x, y, key, filePath, onError));
    }

    private System.Collections.IEnumerator DownloadMaskTile(int z, int x, int y, string key, string filePath, Action<string> onError)
    {
        string url = urlTemplate
            .Replace("{z}", z.ToString())
            .Replace("{x}", x.ToString())
            .Replace("{y}", y.ToString());

        using var req = UnityWebRequest.Get(url);
        req.timeout = 20;
        yield return req.SendWebRequest();

        long code = req.responseCode;

        if (req.result != UnityWebRequest.Result.Success)
        {
            if (code == 404)
            {
                ResolvePending(key, null);
                yield break;
            }

            if (logNon404Errors)
                onError?.Invoke($"Mask download failed: HTTP {code} | {url} | {req.error}");

            ResolvePending(key, null);
            yield break;
        }

        byte[] png = req.downloadHandler.data;
        Debug.Log($"MASK URL: {url}  bytes={(png != null ? png.Length : 0)}");

        if (png == null || png.Length < 8)
        {
            ResolvePending(key, null);
            yield break;
        }


        // Decode PNG to raw 256*256 mask bytes
        byte[] raw = DecodeToMask(png);
        if (raw == null || raw.Length != 256 * 256)
        {
            if (logNon404Errors)
                onError?.Invoke($"Unexpected raw data length. url={url}");

            ResolvePending(key, null);
            yield break;
        }

        // after: byte[] raw = DecodeToMask(png);
        if (raw != null)
        {
            int land = 0;
            for (int i = 0; i < raw.Length; i++) if (raw[i] != 0) land++;
            Debug.Log($"MASK STATS z={z} x={x} y={y} landPixels={land} / {raw.Length}");
        }


        // Save to caches
        PutMem(key, raw);

        if (enableDiskCache)
        {
            try
            {
                string dir = Path.GetDirectoryName(filePath);
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(filePath, raw);
            }
            catch (Exception e)
            {
                if (logNon404Errors)
                    onError?.Invoke($"Disk cache write failed: {e.Message}");
            }
        }

        ResolvePending(key, raw);
    }

    /// <summary>
    /// Returns 256*256 bytes, 0 = water, 255 = land.
    /// Works for:
    /// - BW masks (white=land, black=water)
    /// - colored masks (green=land, blue=water)
    /// </summary>
    private byte[] DecodeToMask(byte[] pngBytes)
    {
        try
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!tex.LoadImage(pngBytes, markNonReadable: false))
                return null;

            if (tex.width != 256 || tex.height != 256)
            {
                Destroy(tex);
                return null;
            }

            var pixels = tex.GetPixels32();
            Destroy(tex);

            if (pixels == null || pixels.Length != 256 * 256)
                return null;

            var raw = new byte[256 * 256];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];

                // If alpha is used, alpha==0 => water
                if (p.a == 0)
                {
                    raw[i] = 0;
                    continue;
                }

                // Luminance for BW masks
                int lum = (p.r + p.g + p.b) / 3;

                bool isLand;
                if (lum >= 200) isLand = true;          // white-ish
                else if (lum <= 55) isLand = false;     // black-ish
                else
                {
                    // Colored mask: land is "greener than blue"
                    isLand = (p.g > p.b + 10) && (p.g > p.r + 10) && (p.g > 40);
                }

                raw[i] = (byte)(isLand ? 255 : 0);
            }

            return raw;
        }
        catch
        {
            return null;
        }
    }

    private void ResolvePending(string key, byte[] data)
    {
        if (!pending.TryGetValue(key, out var waiters)) return;
        pending.Remove(key);

        for (int i = 0; i < waiters.Count; i++)
        {
            try { waiters[i]?.Invoke(data); }
            catch { /* ignore */ }
        }
    }

    private void PutMem(string key, byte[] data)
    {
        if (!enableMemoryCache || data == null) return;

        mem[key] = data;
        TouchLRU(key);

        while (mem.Count > Mathf.Max(1, memoryCacheMaxTiles))
        {
            string oldKey = lru.Last.Value;
            lru.RemoveLast();
            lruNodes.Remove(oldKey);
            mem.Remove(oldKey);
        }
    }

    private void TouchLRU(string key)
    {
        if (!enableMemoryCache) return;

        if (lruNodes.TryGetValue(key, out var node))
        {
            lru.Remove(node);
            lru.AddFirst(node);
        }
        else
        {
            var n = new LinkedListNode<string>(key);
            lru.AddFirst(n);
            lruNodes[key] = n;
        }
    }
}
