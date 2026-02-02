using UnityEngine;

public class LatLonSpawner : MonoBehaviour
{
    [Header("Target location")]
    public double latitude = 45.8150;
    public double longitude = 15.9819;

    [Header("References")]
    public ChunkManager chunkManager;

    [Header("Settings")]
    public bool teleportOnStart = true;

    private void Start()
    {
        if (!teleportOnStart) return;
        TeleportToLatLon(latitude, longitude);
    }

    [ContextMenu("Teleport To LatLon (Inspector values)")]
    public void TeleportToLatLonMenu()
    {
        TeleportToLatLon(latitude, longitude);
    }

    public void TeleportToLatLon(double lat, double lon)
    {
        if (chunkManager == null || chunkManager.config == null)
        {
            Debug.LogError("LatLonSpawner: missing chunkManager or chunkManager.config");
            return;
        }

        int z = chunkManager.config.zoom;

        // ✅ Global pixel coords (top-down) at this zoom
        Vector2Long px = LatLonToGlobalPixels(lat, lon, z);

        chunkManager.TeleportToGlobalPx(px.x, px.y);

        // (opcionalno) za debug: i tile u kojem se nalazi
        long tx = px.x / 256L;
        long ty = px.y / 256L;
        Debug.Log($"Teleport lat={lat}, lon={lon} => z={z} globalPx=({px.x},{px.y}) tile=({tx},{ty}) inTile=({px.x - tx * 256},{px.y - ty * 256})");
    }

    // Returns GLOBAL pixel coords in slippy space (top-down, y=0 at top)
    public static Vector2Long LatLonToGlobalPixels(double lat, double lon, int z)
    {
        double n = System.Math.Pow(2.0, z);            // tiles per axis
        double worldPx = n * 256.0;                    // pixels per axis

        // X in pixels
        double xTile = (lon + 180.0) / 360.0 * n;      // 0..n
        double xPx = xTile * 256.0;

        // Y in pixels (WebMercator, top-down)
        double latRad = lat * System.Math.PI / 180.0;
        double yTile = (1.0 - System.Math.Asinh(System.Math.Tan(latRad)) / System.Math.PI) / 2.0 * n;
        double yPx = yTile * 256.0;

        long gx = (long)System.Math.Floor(xPx);
        long gy = (long)System.Math.Floor(yPx);

        // clamp to world
        long max = (long)worldPx - 1;
        if (gx < 0) gx = 0;
        if (gy < 0) gy = 0;
        if (gx > max) gx = max;
        if (gy > max) gy = max;

        return new Vector2Long(gx, gy);
    }

    public readonly struct Vector2Long
    {
        public readonly long x;
        public readonly long y;
        public Vector2Long(long x, long y) { this.x = x; this.y = y; }
    }
}
