using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class ChunkManager : MonoBehaviour
{
    [Header("References")]
    public WorldConfig config;

    [Tooltip("OPTIONAL: base placeholder (default land/water). Can be null.")]
    public Tilemap baseTilemap;

    [Tooltip("GROUND: final land/water + variants (normal tile grid).")]
    public Tilemap groundTerrainTilemap;

    [Tooltip("GROUND: coast overlay (vertex grid, offset 0.5/0.5).")]
    public Tilemap groundCoastTilemap;

    public LandMaskProvider landMask;
    public Transform player;

    [Header("Scale")]
    public float unityUnitsPerTile = 1f;

    [Header("Streaming")]
    public int maxLoadsPerSecond = 4;

    [Header("Floating origin")]
    public int recenterThresholdTiles = 256;

    [Header("Mask sampling")]
    [Range(0, 255)]
    public int landThreshold = 128;

    // Events for other systems
    public event Action<ChunkCoord, long, long, Dictionary<(int, int), byte[]>> ChunkBuilt;
    public event Action<ChunkCoord> ChunkUnloaded;
    public event Action<int, int> Recentred; // delta in LOCAL tile units to apply to spawned world objects/tiles

    public long DrawOriginGlobalX => drawOriginGlobalX;
    public long DrawOriginGlobalY => drawOriginGlobalY;

    private long globalUnityOriginX = 0;
    private long globalUnityOriginY = 0;

    private long drawOriginGlobalX = 0;
    private long drawOriginGlobalY = 0;

    private ChunkCoord centerChunk;
    private bool hasCenter = false;

    private readonly HashSet<ChunkCoord> neededNow = new();

    // cached chunk tile blocks
    private readonly Dictionary<ChunkCoord, TileBase[]> chunkBase = new();    // optional
    private readonly Dictionary<ChunkCoord, TileBase[]> chunkGround = new();  // size*size
    private readonly Dictionary<ChunkCoord, TileBase[]> chunkCoast = new();   // (size+1)*(size+1)

    private readonly HashSet<ChunkCoord> loading = new();
    private readonly Queue<ChunkCoord> queue = new();

    private int Zoom => config.zoom;
    private long WorldTiles => 1L << Zoom;
    private long WorldPxSize => 256L * WorldTiles;

    private void Start()
    {
        if (config == null || groundTerrainTilemap == null || groundCoastTilemap == null || landMask == null || player == null) return;

        StartCoroutine(LoaderLoop());

        player.position = new Vector3(0.5f * unityUnitsPerTile, 0.5f * unityUnitsPerTile, player.position.z);
        ForceRecomputeFromPlayerPublic();
    }

    public void TeleportToGlobalPx(long globalPxX, long globalPxYTopDown)
    {
        long globalUnityTileX = globalPxX;
        long globalUnityTileY = (WorldPxSize - 1) - globalPxYTopDown;

        globalUnityOriginX = globalUnityTileX;
        globalUnityOriginY = globalUnityTileY;

        drawOriginGlobalX = globalUnityTileX;
        drawOriginGlobalY = globalUnityTileY;

        player.position = new Vector3(0.5f * unityUnitsPerTile, 0.5f * unityUnitsPerTile, player.position.z);

        HardResetAndRebuild();
    }

    public void ForceRecomputeFromPlayerPublic() => ForceRecomputeFromPlayer();

    [ContextMenu("Hard Reset Streaming")]
    public void HardResetAndRebuild()
    {
        baseTilemap?.ClearAllTiles();
        groundTerrainTilemap?.ClearAllTiles();
        groundCoastTilemap?.ClearAllTiles();

        foreach (var cc in chunkGround.Keys)
            ChunkUnloaded?.Invoke(cc);

        neededNow.Clear();
        chunkBase.Clear();
        chunkGround.Clear();
        chunkCoast.Clear();
        loading.Clear();
        queue.Clear();
        hasCenter = false;

        ForceRecomputeFromPlayer();
    }

    private void Update()
    {
        if (config == null || player == null || groundTerrainTilemap == null || groundCoastTilemap == null || landMask == null) return;

        int localTileX = LocalTileFromWorldPos(player.position.x);
        int localTileY = LocalTileFromWorldPos(player.position.y);

        if (recenterThresholdTiles > 0)
        {
            if (Mathf.Abs(localTileX) > recenterThresholdTiles || Mathf.Abs(localTileY) > recenterThresholdTiles)
            {
                globalUnityOriginX += localTileX;
                globalUnityOriginY += localTileY;

                drawOriginGlobalX += localTileX;
                drawOriginGlobalY += localTileY;

                player.position -= new Vector3(localTileX * unityUnitsPerTile, localTileY * unityUnitsPerTile, 0f);

                RedrawAllLoadedChunks();

                // everyone else (interactable tiles, markers) must shift too
                Recentred?.Invoke(-localTileX, -localTileY);

                ForceRecomputeFromPlayer();
                return;
            }
        }

        long playerGlobalUnityTileX = globalUnityOriginX + localTileX;
        long playerGlobalUnityTileY = globalUnityOriginY + localTileY;

        UpdateStreaming(playerGlobalUnityTileX, playerGlobalUnityTileY, false);
    }

    private int LocalTileFromWorldPos(float worldPos) => Mathf.FloorToInt(worldPos / unityUnitsPerTile);

    private void ForceRecomputeFromPlayer()
    {
        int localTileX = LocalTileFromWorldPos(player.position.x);
        int localTileY = LocalTileFromWorldPos(player.position.y);

        long playerGlobalUnityTileX = globalUnityOriginX + localTileX;
        long playerGlobalUnityTileY = globalUnityOriginY + localTileY;

        UpdateStreaming(playerGlobalUnityTileX, playerGlobalUnityTileY, true);
    }

    private void UpdateStreaming(long playerGlobalUnityTileX, long playerGlobalUnityTileY, bool force)
    {
        int cx = FloorDivToInt(playerGlobalUnityTileX, config.chunkSize);
        int cy = FloorDivToInt(playerGlobalUnityTileY, config.chunkSize);
        var newCenter = new ChunkCoord(cx, cy);

        if (!force && hasCenter && newCenter.Equals(centerChunk))
            return;

        hasCenter = true;
        centerChunk = newCenter;

        neededNow.Clear();
        for (int dy = -config.activeRadius; dy <= config.activeRadius; dy++)
            for (int dx = -config.activeRadius; dx <= config.activeRadius; dx++)
                neededNow.Add(new ChunkCoord(centerChunk.cx + dx, centerChunk.cy + dy));

        var toRemove = new List<ChunkCoord>();
        foreach (var kv in chunkGround)
            if (!neededNow.Contains(kv.Key))
                toRemove.Add(kv.Key);

        foreach (var cc in toRemove)
        {
            ClearChunkLocal(cc);
            ChunkUnloaded?.Invoke(cc);

            chunkBase.Remove(cc);
            chunkGround.Remove(cc);
            chunkCoast.Remove(cc);
            loading.Remove(cc);
        }

        PruneQueue();

        foreach (var cc in neededNow)
        {
            if (chunkGround.ContainsKey(cc) || loading.Contains(cc))
                continue;

            loading.Add(cc);
            queue.Enqueue(cc);

            int size = config.chunkSize;

            // placeholders: base can be water, ground empty (or water), coast empty
            var phBase = baseTilemap != null ? MakeSolidBlock(size, config.waterTile) : null;
            var phGround = MakeSolidBlock(size, config.waterTile);
            var phCoast = new TileBase[(size + 1) * (size + 1)];

            if (phBase != null) chunkBase[cc] = phBase;
            chunkGround[cc] = phGround;
            chunkCoast[cc] = phCoast;

            DrawChunkLocal(cc, phBase, phGround, phCoast);
        }
    }

    private void PruneQueue()
    {
        if (queue.Count == 0) return;
        var arr = queue.ToArray();
        queue.Clear();
        foreach (var cc in arr)
        {
            if (neededNow.Contains(cc))
                queue.Enqueue(cc);
            else
                loading.Remove(cc);
        }
    }

    private void RedrawAllLoadedChunks()
    {
        foreach (var cc in chunkGround.Keys)
        {
            chunkBase.TryGetValue(cc, out var b);
            DrawChunkLocal(cc, b, chunkGround[cc], chunkCoast[cc]);
        }
    }

    private IEnumerator LoaderLoop()
    {
        float minDelay = (maxLoadsPerSecond <= 0) ? 0f : (1f / maxLoadsPerSecond);

        while (true)
        {
            if (queue.Count == 0) { yield return null; continue; }

            var cc = queue.Dequeue();
            if (!neededNow.Contains(cc))
            {
                loading.Remove(cc);
                continue;
            }

            yield return BuildChunkFromMaskTiles(cc);
            loading.Remove(cc);

            if (minDelay > 0f) yield return new WaitForSeconds(minDelay);
            else yield return null;
        }
    }

    private long UnityTileToGlobalPxX(long globalUnityTileX) => Mod(globalUnityTileX, WorldPxSize);

    private long UnityTileToGlobalPxY(long globalUnityTileY)
    {
        long topDown = (WorldPxSize - 1) - globalUnityTileY;
        return System.Math.Clamp(topDown, 0, WorldPxSize - 1);
    }

    private int WrapTileX(long tx) => (int)Mod(tx, WorldTiles);
    private int ClampTileY(long ty) => (int)System.Math.Clamp(ty, 0, WorldTiles - 1);

    private IEnumerator BuildChunkFromMaskTiles(ChunkCoord cc)
    {
        int size = config.chunkSize;
        long baseGlobalUnityX = (long)cc.cx * size;
        long baseGlobalUnityY = (long)cc.cy * size;

        var neededTiles = new HashSet<(int tx, int ty)>();
        for (int y = -1; y <= size; y++)
        {
            for (int x = -1; x <= size; x++)
            {
                long gx = baseGlobalUnityX + x;
                long gy = baseGlobalUnityY + y;

                long pxX = UnityTileToGlobalPxX(gx);
                long pxY = UnityTileToGlobalPxY(gy);

                int tx = WrapTileX(FloorDivLong(pxX, 256));
                int ty = ClampTileY(FloorDivLong(pxY, 256));
                neededTiles.Add((tx, ty));
            }
        }

        var maskDict = new Dictionary<(int, int), byte[]>();

        foreach (var t in neededTiles)
        {
            bool done = false;
            byte[] got = null;

            landMask.RequestMaskPixels(
                config.zoom, t.tx, t.ty,
                pixels => { got = pixels; done = true; },
                err => { done = true; }
            );

            while (!done) yield return null;

            if (got != null && got.Length == 256 * 256)
                maskDict[(t.tx, t.ty)] = got;
        }

        var groundArr = new TileBase[size * size];
        var coastArr = new TileBase[(size + 1) * (size + 1)];

        TileBase landDefault = config.grassTile != null ? config.grassTile : config.waterTile;
        TileBase waterDefault = config.waterTile != null ? config.waterTile : landDefault;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                long gx = baseGlobalUnityX + x;
                long gy = baseGlobalUnityY + y;

                bool isLand = SampleIsLand(gx, gy, maskDict);
                int idx = y * size + x;

                // ground tilemap = final variants
                groundArr[idx] = isLand
                    ? PickLandVariant(gx, gy, landDefault)
                    : PickWaterVariant(gx, gy, waterDefault);
            }
            yield return null;
        }

        for (int y = 0; y <= size; y++)
        {
            for (int x = 0; x <= size; x++)
            {
                long ox = baseGlobalUnityX + x;
                long oy = baseGlobalUnityY + y;

                coastArr[y * (size + 1) + x] = PickCoastTile_MarchingSquares_NoSkip(ox, oy, maskDict);
            }
            yield return null;
        }

        if (!neededNow.Contains(cc))
            yield break;

        chunkGround[cc] = groundArr;
        chunkCoast[cc] = coastArr;

        // base stays as placeholder (or you can clear it if you want)
        chunkBase.TryGetValue(cc, out var baseArr);

        DrawChunkLocal(cc, baseArr, groundArr, coastArr);

        ChunkBuilt?.Invoke(cc, baseGlobalUnityX, baseGlobalUnityY, maskDict);
    }

    private bool SampleIsLand(long globalUnityX, long globalUnityY, Dictionary<(int, int), byte[]> maskDict)
    {
        long pxX = UnityTileToGlobalPxX(globalUnityX);
        long pxY = UnityTileToGlobalPxY(globalUnityY);

        int tx = WrapTileX(FloorDivLong(pxX, 256));
        int ty = ClampTileY(FloorDivLong(pxY, 256));

        int inX = (int)(pxX - (long)tx * 256);
        int inY = (int)(pxY - (long)ty * 256);

        inX = Mathf.Clamp(inX, 0, 255);
        inY = Mathf.Clamp(inY, 0, 255);

        if (maskDict.TryGetValue((tx, ty), out var mask))
        {
            byte v = mask[inY * 256 + inX];
            return v >= landThreshold;
        }

        return false;
    }

    private TileBase PickCoastTile_MarchingSquares_NoSkip(long ox, long oy, Dictionary<(int, int), byte[]> maskDict)
    {
        if (config.coastByMask == null || config.coastByMask.Length < 16)
            return null;

        bool sw = SampleIsLand(ox - 1, oy - 1, maskDict);
        bool se = SampleIsLand(ox, oy - 1, maskDict);
        bool ne = SampleIsLand(ox, oy, maskDict);
        bool nw = SampleIsLand(ox - 1, oy, maskDict);

        int m = (sw ? 1 : 0) | (se ? 2 : 0) | (ne ? 4 : 0) | (nw ? 8 : 0);

        return config.coastByMask[m];
    }

    private TileBase PickLandVariant(long gx, long gy, TileBase defaultLand)
    {
        var arr = config.landDecorTiles;
        if (arr == null || arr.Length == 0) return defaultLand;
        if (config.landDecorChance <= 0f) return defaultLand;

        uint h = Hash2D((int)gx, (int)gy, config.landDecorSeed);
        float r = (h & 0xFFFF) / 65535f;

        if (r >= config.landDecorChance) return defaultLand;

        int i = (int)((h >> 16) % (uint)arr.Length);
        return arr[i] != null ? arr[i] : defaultLand;
    }

    private TileBase PickWaterVariant(long gx, long gy, TileBase defaultWater)
    {
        var arr = config.waterDecorTiles;
        if (arr == null || arr.Length == 0) return defaultWater;
        if (config.waterDecorChance <= 0f) return defaultWater;

        uint h = Hash2D((int)gx, (int)gy, config.waterDecorSeed);
        float r = (h & 0xFFFF) / 65535f;

        if (r >= config.waterDecorChance) return defaultWater;

        int i = (int)((h >> 16) % (uint)arr.Length);
        return arr[i] != null ? arr[i] : defaultWater;
    }

    private static uint Hash2D(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)seed;
            h ^= (uint)(x * 0x8da6b343);
            h ^= (uint)(y * 0xd8163841);
            h *= 0xcb1ab31f;
            h ^= h >> 13;
            h *= 0x9e3779b1;
            h ^= h >> 16;
            return h;
        }
    }

    private void DrawChunkLocal(ChunkCoord cc, TileBase[] baseTiles, TileBase[] groundTiles, TileBase[] coastTiles)
    {
        int size = config.chunkSize;

        long baseGlobalX = (long)cc.cx * size;
        long baseGlobalY = (long)cc.cy * size;

        long lx = baseGlobalX - drawOriginGlobalX;
        long ly = baseGlobalY - drawOriginGlobalY;

        if (lx < int.MinValue + 2048 || lx > int.MaxValue - 2048 ||
            ly < int.MinValue + 2048 || ly > int.MaxValue - 2048)
            return;

        var terrainBounds = new BoundsInt((int)lx, (int)ly, 0, size, size, 1);

        if (baseTilemap != null && baseTiles != null)
            baseTilemap.SetTilesBlock(terrainBounds, baseTiles);

        groundTerrainTilemap.SetTilesBlock(terrainBounds, groundTiles);

        var coastBounds = new BoundsInt((int)lx, (int)ly, 0, size + 1, size + 1, 1);
        groundCoastTilemap.SetTilesBlock(coastBounds, coastTiles);
    }

    private void ClearChunkLocal(ChunkCoord cc)
    {
        int size = config.chunkSize;

        long baseGlobalX = (long)cc.cx * size;
        long baseGlobalY = (long)cc.cy * size;

        long lx = baseGlobalX - drawOriginGlobalX;
        long ly = baseGlobalY - drawOriginGlobalY;

        if (lx < int.MinValue + 2048 || lx > int.MaxValue - 2048 ||
            ly < int.MinValue + 2048 || ly > int.MaxValue - 2048)
            return;

        var emptyTerrain = new TileBase[size * size];
        var emptyCoast = new TileBase[(size + 1) * (size + 1)];

        var terrainBounds = new BoundsInt((int)lx, (int)ly, 0, size, size, 1);
        var coastBounds = new BoundsInt((int)lx, (int)ly, 0, size + 1, size + 1, 1);

        baseTilemap?.SetTilesBlock(terrainBounds, emptyTerrain);
        groundTerrainTilemap.SetTilesBlock(terrainBounds, emptyTerrain);
        groundCoastTilemap.SetTilesBlock(coastBounds, emptyCoast);
    }

    private static TileBase[] MakeSolidBlock(int size, TileBase tile)
    {
        var arr = new TileBase[size * size];
        for (int i = 0; i < arr.Length; i++) arr[i] = tile;
        return arr;
    }

    private static long Mod(long a, long m)
    {
        long r = a % m;
        if (r < 0) r += m;
        return r;
    }

    private static long FloorDivLong(long a, long b)
    {
        long q = a / b;
        long r = a % b;
        if (r != 0 && ((r > 0) != (b > 0))) q--;
        return q;
    }

    private static int FloorDivToInt(long a, int b)
    {
        long q = FloorDivLong(a, b);
        if (q < int.MinValue) return int.MinValue;
        if (q > int.MaxValue) return int.MaxValue;
        return (int)q;
    }
}
