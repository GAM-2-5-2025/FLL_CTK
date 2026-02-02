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

    [Header("Tile scheme")]
    [Tooltip("Uključi ako backend koristi TMS Y (y=0 dolje). Ovo popravlja 'svijet naopačke'.")]
    public bool serverUsesTmsY = true;

    [Header("Caching")]
    public bool enableDiskCache = true;
    public bool enableMemoryCache = true;
    public int memoryCacheMaxTiles = 256;

    [Header("Diagnostics")]
    public bool logNon404Errors = true;

    [Header("Mask decode")]
    [Range(0, 255)]
    public int binarizeThreshold = 128;
    public bool binarizeAfterDecode = true;

    private readonly Dictionary<string, byte[]> mem = new();
    private readonly LinkedList<string> lru = new();
    private readonly Dictionary<string, LinkedListNode<string>> lruNodes = new();
    private readonly Dictionary<string, List<Action<byte[]>>> pending = new();

    private string CacheDir => Path.Combine(Application.persistentDataPath, "maskcache");

    private void Awake()
    {
        if (enableDiskCache) Directory.CreateDirectory(CacheDir);
    }

    [ContextMenu("Print Mask Cache Path")]
    public void PrintMaskCachePath()
    {
        Debug.Log($"Mask cache path: {CacheDir}");
    }

    [ContextMenu("Clear Mask Cache")]
    public void ClearMaskCache()
    {
        try
        {
            if (Directory.Exists(CacheDir))
                Directory.Delete(CacheDir, true);
            Directory.CreateDirectory(CacheDir);
            Debug.Log($"Cleared mask cache: {CacheDir}");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Failed to clear cache: {e.Message}");
        }
    }

    /// <summary>
    /// Returns raw 256*256 bytes in TOP-DOWN order.
    /// raw[y*256 + x] corresponds to PNG pixel (x,y) where y=0 is TOP row.
    /// 0 = water, 255 = land (white).
    /// On 404 -> null.
    /// </summary>
    public void RequestMaskPixels(int z, int x, int y, Action<byte[]> onDone, Action<string> onError = null)
    {
        string key = $"{z}_{x}_{y}";
        string filePath = Path.Combine(CacheDir, $"{z}", $"{x}", $"{y}.bin");

        // RAM cache
        if (enableMemoryCache && mem.TryGetValue(key, out var cached))
        {
            TouchLRU(key);
            onDone?.Invoke(cached);
            return;
        }

        // Disk cache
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
                File.Delete(filePath);
            }
            catch (Exception e)
            {
                if (logNon404Errors) onError?.Invoke($"Disk cache read failed: {e.Message}");
            }
        }

        // Deduplicate
        if (pending.TryGetValue(key, out var waiters))
        {
            waiters.Add(onDone);
            return;
        }
        pending[key] = new List<Action<byte[]>>() { onDone };

        StartCoroutine(DownloadMaskTile(z, x, y, key, filePath, onError));
    }

    private System.Collections.IEnumerator DownloadMaskTile(int z, int x, int y, string key, string filePath, Action<string> onError)
    {
        int yForUrl = y;
        if (serverUsesTmsY)
        {
            int n = 1 << z;
            yForUrl = (n - 1) - y;
        }

        string url = urlTemplate
            .Replace("{z}", z.ToString())
            .Replace("{x}", x.ToString())
            .Replace("{y}", yForUrl.ToString());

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
        if (png == null || png.Length < 8)
        {
            ResolvePending(key, null);
            yield break;
        }

        byte[] raw = DecodeToMask_TopDown(png);
        if (raw == null || raw.Length != 256 * 256)
        {
            if (logNon404Errors) onError?.Invoke($"Decode failed or wrong size. url={url}");
            ResolvePending(key, null);
            yield break;
        }

        if (binarizeAfterDecode)
            BinarizeInPlace(raw, (byte)binarizeThreshold);

        PutMem(key, raw);

        if (enableDiskCache)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                File.WriteAllBytes(filePath, raw);
            }
            catch (Exception e)
            {
                if (logNon404Errors) onError?.Invoke($"Disk cache write failed: {e.Message}");
            }
        }

        ResolvePending(key, raw);
    }

    // Unity GetPixels32 gives bottom-left origin -> convert to TOP-DOWN
    private byte[] DecodeToMask_TopDown(byte[] pngBytes)
    {
        try
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!tex.LoadImage(pngBytes, markNonReadable: false))
                return null;

            if (tex.width != 256 || tex.height != 256)
            {
                if (Application.isPlaying) Destroy(tex); else DestroyImmediate(tex);
                return null;
            }

            var pixels = tex.GetPixels32(); // bottom-up
            if (Application.isPlaying) Destroy(tex); else DestroyImmediate(tex);

            if (pixels == null || pixels.Length != 256 * 256)
                return null;

            var raw = new byte[256 * 256];

            for (int yTop = 0; yTop < 256; yTop++)
            {
                int yBottom = 255 - yTop;
                int rowTop = yTop * 256;
                int rowBottom = yBottom * 256;

                for (int x = 0; x < 256; x++)
                {
                    var p = pixels[rowBottom + x];
                    int lum = (p.r + p.g + p.b) / 3;
                    raw[rowTop + x] = (byte)lum;
                }
            }

            return raw;
        }
        catch
        {
            return null;
        }
    }

    private static void BinarizeInPlace(byte[] raw, byte threshold)
    {
        for (int i = 0; i < raw.Length; i++)
            raw[i] = (raw[i] >= threshold) ? (byte)255 : (byte)0;
    }

    private void ResolvePending(string key, byte[] data)
    {
        if (!pending.TryGetValue(key, out var waiters)) return;
        pending.Remove(key);

        for (int i = 0; i < waiters.Count; i++)
        {
            try { waiters[i]?.Invoke(data); } catch { }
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
