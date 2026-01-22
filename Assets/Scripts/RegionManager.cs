using System;
using UnityEngine;

public class RegionManager : MonoBehaviour
{
    [Header("Region settings")]
    public int zoom = 14;

    [Tooltip("Region size in slippy tiles (each slippy tile is 256x256 pixels). Example: 16 => 16x16 slippy tiles.")]
    public int regionSizeSlippyTiles = 16;

    [Header("Start region (optional)")]
    public int startRegionX = 557;
    public int startRegionY = 365;

    [Header("Spawn inside region (game tiles / pixels)")]
    [Tooltip("Spawn position inside the region, in game tiles (= slippy pixels).")]
    public Vector2Int spawnLocalTile = new Vector2Int(128, 128);

    public event Action OnRegionChanged;

    // Public properties used by ChunkManager
    public int Zoom => zoom;
    public int RegionSizeSlippyTiles => regionSizeSlippyTiles;

    // Base slippy tile of this region at this zoom (top-left tile of region)
    public int BaseTileX { get; private set; }
    public int BaseTileY { get; private set; }

    // Region origin in GLOBAL slippy pixels (top-left corner of region)
    // ChunkManager uses:
    // globalPxX = OriginPx + worldX
    // globalPxY = OriginPy - 1 - worldY
    public int OriginPx { get; private set; }
    public int OriginPy { get; private set; }

    // Region size in GAME tiles (we use 1 game tile = 1 slippy pixel)
    public int RegionSizeGameTiles => regionSizeSlippyTiles * 256;

    private int currentRegionX;
    private int currentRegionY;

    private void Start()
    {
        // Initialize region on start
        SetRegion(zoom, startRegionX, startRegionY, regionSizeSlippyTiles, invokeEvent: false);
        OnRegionChanged?.Invoke();
    }

    /// <summary>
    /// Change region (atlas cell).
    /// </summary>
    public void SetRegion(int newZoom, int regionX, int regionY, int newRegionSizeSlippyTiles)
    {
        SetRegion(newZoom, regionX, regionY, newRegionSizeSlippyTiles, invokeEvent: true);
    }

    private void SetRegion(int newZoom, int regionX, int regionY, int newRegionSizeSlippyTiles, bool invokeEvent)
    {
        zoom = newZoom;
        regionSizeSlippyTiles = Mathf.Max(1, newRegionSizeSlippyTiles);

        currentRegionX = regionX;
        currentRegionY = regionY;

        // Base slippy tile coordinate of this region
        BaseTileX = currentRegionX * regionSizeSlippyTiles;
        BaseTileY = currentRegionY * regionSizeSlippyTiles;

        // Convert base tile to GLOBAL pixel origin (top-left corner)
        OriginPx = BaseTileX * 256;
        OriginPy = BaseTileY * 256;

        // Clamp default spawn to region bounds (game tiles)
        int max = RegionSizeGameTiles - 1;
        spawnLocalTile = new Vector2Int(
            Mathf.Clamp(spawnLocalTile.x, 0, max),
            Mathf.Clamp(spawnLocalTile.y, 0, max)
        );

        if (invokeEvent)
            OnRegionChanged?.Invoke();

        Debug.Log($"Region set: z={zoom} region=({currentRegionX},{currentRegionY}) baseTile=({BaseTileX},{BaseTileY}) originPx=({OriginPx},{OriginPy})");
    }

    public Vector2Int GetDefaultSpawnLocalTile()
    {
        return spawnLocalTile;
    }

    // Optional helper if you want to set spawn too
    public void SetSpawnLocalTile(Vector2Int localTile)
    {
        int max = RegionSizeGameTiles - 1;
        spawnLocalTile = new Vector2Int(
            Mathf.Clamp(localTile.x, 0, max),
            Mathf.Clamp(localTile.y, 0, max)
        );
    }
}
