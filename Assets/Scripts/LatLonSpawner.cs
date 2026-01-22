using UnityEngine;

public class LatLonSpawner : MonoBehaviour
{
    [Header("Target location")]
    public double latitude = 45.8150;   // Zagreb default
    public double longitude = 15.9819;

    [Header("References")]
    public RegionManager regionManager;
    public ChunkManager chunkManager; // so we can force refresh after changing region
    public Transform player;

    [Header("Settings")]
    public int zoom = 14;
    public int regionSizeSlippyTiles = 16; // 16x16 = one region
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
        if (regionManager == null || chunkManager == null || player == null)
        {
            Debug.LogError("LatLonSpawner: missing regionManager/chunkManager/player reference.");
            return;
        }

        // 1) lat/lon -> slippy tile (at zoom)
        var tile = LatLonToSlippyTile(lat, lon, zoom);
        int tileX = tile.x;
        int tileY = tile.y;

        // 2) tile -> region indices
        int regionX = Mathf.FloorToInt(tileX / (float)regionSizeSlippyTiles);
        int regionY = Mathf.FloorToInt(tileY / (float)regionSizeSlippyTiles);

        // 3) local tile inside region (0..regionSize*256-1)
        int baseTileX = regionX * regionSizeSlippyTiles;
        int baseTileY = regionY * regionSizeSlippyTiles;

        int localSlippyTileX = tileX - baseTileX; // 0..15
        int localSlippyTileY = tileY - baseTileY; // 0..15

        // we’ll spawn at center of that slippy tile => +128 px
        int localPixelX = localSlippyTileX * 256 + 128;
        int localPixelY = localSlippyTileY * 256 + 128;

        // 4) Tell RegionManager to switch region (you must have a method like this)
        regionManager.SetRegion(zoom, regionX, regionY, regionSizeSlippyTiles);

        // 5) Move player inside region in game-tile coords
        // In your setup: 1 game tile = 1 slippy pixel (same scale you used)
        // If you use different scaling, adjust here.
        player.position = new Vector3((localPixelX + 0.5f) * chunkManager.unityUnitsPerTile,
                                     (localPixelY + 0.5f) * chunkManager.unityUnitsPerTile,
                                      player.position.z);

        // 6) Force chunks to recompute NOW
        chunkManager.SendMessage("ForceRecomputeFromPlayer", SendMessageOptions.DontRequireReceiver);

        Debug.Log($"Teleported to lat={lat}, lon={lon} => z={zoom} region=({regionX},{regionY}) spawnPx=({localPixelX},{localPixelY})");
    }

    // Slippy formulas
    public static Vector2Int LatLonToSlippyTile(double lat, double lon, int z)
    {
        double n = System.Math.Pow(2.0, z);
        int x = (int)System.Math.Floor((lon + 180.0) / 360.0 * n);

        double latRad = lat * System.Math.PI / 180.0;
        double yFloat = (1.0 - System.Math.Asinh(System.Math.Tan(latRad)) / System.Math.PI) / 2.0 * n;
        int y = (int)System.Math.Floor(yFloat);

        return new Vector2Int(x, y);
    }
}
