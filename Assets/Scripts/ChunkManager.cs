using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class ChunkManager : MonoBehaviour
{
    [Header("References")]
    public WorldConfig config;
    public Tilemap tilemap;
    public LandMaskProvider landMask;
    public RegionManager regionManager;
    public Transform player;

    [Header("Scale")]
    public float unityUnitsPerTile = 1f;

    [Header("Streaming")]
    public int maxLoadsPerSecond = 2;
    public TileBase placeholderTile;

    [Header("Region bounds")]
    public bool constrainToRegion = true; // <-- ako želiš cijeli svijet: stavi FALSE

    [Header("Floating origin")]
    public bool enableFloatingOrigin = false;
    public int recenterThresholdTiles = 2048;

    private int anchorPx;
    private int anchorPy;

    private int worldOffsetTilesX = 0;
    private int worldOffsetTilesY = 0;

    private int originWorldTileX = 0;
    private int originWorldTileY = 0;

    private ChunkCoord centerChunk;
    private bool hasCenter = false;

    private readonly HashSet<ChunkCoord> neededNow = new();
    private readonly Dictionary<ChunkCoord, TileBase[]> chunkTiles = new();
    private readonly HashSet<ChunkCoord> loading = new();

    // build tokens to prevent stale overwrites
    private readonly Dictionary<ChunkCoord, int> buildToken = new();

    private struct QueueItem
    {
        public ChunkCoord cc;
        public int token;
        public QueueItem(ChunkCoord c, int t) { cc = c; token = t; }
    }
    private readonly Queue<QueueItem> queue = new();

    private void Awake()
    {
        if (placeholderTile == null && config != null)
            placeholderTile = config.waterTile;

        if (regionManager != null)
            regionManager.OnRegionChanged += HandleRegionChanged;
    }

    private void Start()
    {
        ApplyRegionAnchor();
        RespawnPlayerInRegionCentered();
        StartCoroutine(LoaderLoop());
        ForceRecomputeFromPlayer();
    }

    private void OnDestroy()
    {
        if (regionManager != null)
            regionManager.OnRegionChanged -= HandleRegionChanged;
    }

    private void HandleRegionChanged()
    {
        ApplyRegionAnchor();
        ResetStreamingState();
        RespawnPlayerInRegionCentered();
        ForceRecomputeFromPlayer();
    }

    private void ApplyRegionAnchor()
    {
        // anchorPx/anchorPy se koriste samo ako radiš "region mode".
        // Ako constrainToRegion=false, i dalje mogu ostati, ali nećeš clampati tile range.
        anchorPx = regionManager.OriginPx;
        anchorPy = regionManager.OriginPy;
    }

    private void RespawnPlayerInRegionCentered()
    {
        Vector2Int spawn = regionManager.GetDefaultSpawnLocalTile();
        player.position = new Vector3((spawn.x + 0.5f) * unityUnitsPerTile,
                                      (spawn.y + 0.5f) * unityUnitsPerTile,
                                       player.position.z);

        worldOffsetTilesX = 0;
        worldOffsetTilesY = 0;
        originWorldTileX = 0;
        originWorldTileY = 0;
        tilemap.transform.position = Vector3.zero;
    }

    private void ResetStreamingState()
    {
        tilemap.ClearAllTiles();
        neededNow.Clear();
        chunkTiles.Clear();
        loading.Clear();
        queue.Clear();
        buildToken.Clear();
        hasCenter = false;
    }

    private void Update()
    {
        if (config == null || player == null || regionManager == null) return;

        int localTileX = LocalTileFromWorldPos(player.position.x);
        int localTileY = LocalTileFromWorldPos(player.position.y);

        // Clamp player inside region ONLY if constrainToRegion == true
        if (constrainToRegion)
        {
            int max = regionManager.RegionSizeGameTiles - 1;
            int clampedX = Mathf.Clamp(localTileX, 0, max);
            int clampedY = Mathf.Clamp(localTileY, 0, max);

            if (clampedX != localTileX || clampedY != localTileY)
            {
                player.position = new Vector3(
                    (clampedX + 0.5f) * unityUnitsPerTile,
                    (clampedY + 0.5f) * unityUnitsPerTile,
                    player.position.z
                );
                localTileX = clampedX;
                localTileY = clampedY;
            }
        }

        if (enableFloatingOrigin && recenterThresholdTiles > 0)
        {
            if (Mathf.Abs(localTileX) > recenterThresholdTiles || Mathf.Abs(localTileY) > recenterThresholdTiles)
            {
                worldOffsetTilesX += localTileX;
                worldOffsetTilesY += localTileY;

                player.position -= new Vector3(localTileX * unityUnitsPerTile, localTileY * unityUnitsPerTile, 0f);

                originWorldTileX += localTileX;
                originWorldTileY += localTileY;

                tilemap.transform.position += new Vector3(localTileX * unityUnitsPerTile, localTileY * unityUnitsPerTile, 0f);

                RedrawAllLoadedChunks();
                ForceRecomputeFromPlayer();
                return;
            }
        }

        int playerWorldTileX = worldOffsetTilesX + localTileX;
        int playerWorldTileY = worldOffsetTilesY + localTileY;

        UpdateStreaming(playerWorldTileX, playerWorldTileY, false);
    }

    private int LocalTileFromWorldPos(float worldPos) => Mathf.FloorToInt(worldPos / unityUnitsPerTile);

    private void ForceRecomputeFromPlayer()
    {
        int localTileX = LocalTileFromWorldPos(player.position.x);
        int localTileY = LocalTileFromWorldPos(player.position.y);

        int playerWorldTileX = worldOffsetTilesX + localTileX;
        int playerWorldTileY = worldOffsetTilesY + localTileY;

        UpdateStreaming(playerWorldTileX, playerWorldTileY, true);
    }

    private void UpdateStreaming(int playerWorldTileX, int playerWorldTileY, bool force)
    {
        int cx = FloorDiv(playerWorldTileX, config.chunkSize);
        int cy = FloorDiv(playerWorldTileY, config.chunkSize);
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
        foreach (var kv in chunkTiles)
            if (!neededNow.Contains(kv.Key))
                toRemove.Add(kv.Key);

        foreach (var cc in toRemove)
        {
            ClearChunkLocal(cc);
            chunkTiles.Remove(cc);
            loading.Remove(cc);
            buildToken.Remove(cc);
        }

        PruneQueue();

        foreach (var cc in neededNow)
        {
            if (chunkTiles.ContainsKey(cc) || loading.Contains(cc))
                continue;

            loading.Add(cc);

            int tok = NextBuildToken(cc);
            queue.Enqueue(new QueueItem(cc, tok));

            var ph = MakeSolidBlock(config.chunkSize, placeholderTile);
            chunkTiles[cc] = ph;

            if (IsTokenCurrent(cc, tok))
                DrawChunkLocal(cc, ph);
        }
    }

    private void PruneQueue()
    {
        if (queue.Count == 0) return;
        var arr = queue.ToArray();
        queue.Clear();

        foreach (var item in arr)
        {
            if (!neededNow.Contains(item.cc))
            {
                loading.Remove(item.cc);
                continue;
            }

            if (!IsTokenCurrent(item.cc, item.token))
                continue;

            queue.Enqueue(item);
        }
    }

    private void RedrawAllLoadedChunks()
    {
        foreach (var kv in chunkTiles)
            DrawChunkLocal(kv.Key, kv.Value);
    }

    private IEnumerator LoaderLoop()
    {
        float minDelay = (maxLoadsPerSecond <= 0) ? 0f : (1f / maxLoadsPerSecond);

        while (true)
        {
            if (queue.Count == 0) { yield return null; continue; }

            var item = queue.Dequeue();
            var cc = item.cc;
            var tok = item.token;

            if (!neededNow.Contains(cc) || !IsTokenCurrent(cc, tok))
            {
                loading.Remove(cc);
                continue;
            }

            yield return BuildChunkFromMaskTiles(cc, tok);

            if (IsTokenCurrent(cc, tok))
                loading.Remove(cc);

            if (minDelay > 0f) yield return new WaitForSeconds(minDelay);
            else yield return null;
        }
    }

    // --- Coordinate mapping ---
    private int GlobalPxX(int worldX) => anchorPx + worldX;
    private int GlobalPxY(int worldY) => anchorPy - 1 - worldY;

    private int MaybeClampTileX(int tx)
    {
        if (!constrainToRegion) return tx;
        int min = regionManager.BaseTileX;
        int max = regionManager.BaseTileX + regionManager.RegionSizeSlippyTiles - 1;
        if (tx < min) return min;
        if (tx > max) return max;
        return tx;
    }

    private int MaybeClampTileY(int ty)
    {
        if (!constrainToRegion) return ty;
        int min = regionManager.BaseTileY;
        int max = regionManager.BaseTileY + regionManager.RegionSizeSlippyTiles - 1;
        if (ty < min) return min;
        if (ty > max) return max;
        return ty;
    }

    private IEnumerator BuildChunkFromMaskTiles(ChunkCoord cc, int tok)
    {
        int size = config.chunkSize;
        int baseWorldX = cc.cx * size;
        int baseWorldY = cc.cy * size;

        int minPxX = GlobalPxX(baseWorldX);
        int maxPxX = GlobalPxX(baseWorldX + size - 1);
        int minPxY = GlobalPxY(baseWorldY + size - 1);
        int maxPxY = GlobalPxY(baseWorldY);

        int minTileX = MaybeClampTileX(FloorDiv(minPxX, 256));
        int maxTileX = MaybeClampTileX(FloorDiv(maxPxX, 256));
        int minTileY = MaybeClampTileY(FloorDiv(minPxY, 256));
        int maxTileY = MaybeClampTileY(FloorDiv(maxPxY, 256));

        var maskDict = new Dictionary<(int, int), byte[]>();

        for (int ty = minTileY; ty <= maxTileY; ty++)
        {
            for (int tx = minTileX; tx <= maxTileX; tx++)
            {
                if (!neededNow.Contains(cc) || !IsTokenCurrent(cc, tok))
                    yield break;

                bool done = false;
                byte[] got = null;

                landMask.RequestMaskPixels(
                    config.zoom, tx, ty,
                    pixels => { got = pixels; done = true; },
                    err => { Debug.LogWarning(err); done = true; }
                );

                while (!done)
                {
                    if (!neededNow.Contains(cc) || !IsTokenCurrent(cc, tok))
                        yield break;
                    yield return null;
                }

                if (got != null && got.Length == 256 * 256)
                    maskDict[(tx, ty)] = got;
            }
        }

        var tiles = new TileBase[size * size];

        TileBase landT = config.grassTile != null ? config.grassTile : placeholderTile;
        TileBase waterT = config.waterTile != null ? config.waterTile : placeholderTile;
        if (waterT == null) waterT = landT;

        for (int y = 0; y < size; y++)
        {
            if (!neededNow.Contains(cc) || !IsTokenCurrent(cc, tok))
                yield break;

            for (int x = 0; x < size; x++)
            {
                int worldX = baseWorldX + x;
                int worldY = baseWorldY + y;

                int pxX = GlobalPxX(worldX);
                int pxY = GlobalPxY(worldY);

                int tx = MaybeClampTileX(FloorDiv(pxX, 256));
                int ty = MaybeClampTileY(FloorDiv(pxY, 256));

                int px = pxX - tx * 256;
                int py = pxY - ty * 256;

                bool isLand = false;
                if (maskDict.TryGetValue((tx, ty), out var mask))
                {
                    px = Mathf.Clamp(px, 0, 255);
                    py = Mathf.Clamp(py, 0, 255);
                    isLand = mask[py * 256 + px] != 0;
                }

                tiles[y * size + x] = isLand ? landT : waterT;
            }

            yield return null;
        }

        if (!neededNow.Contains(cc) || !IsTokenCurrent(cc, tok))
            yield break;

        chunkTiles[cc] = tiles;
        DrawChunkLocal(cc, tiles);
    }

    private void DrawChunkLocal(ChunkCoord cc, TileBase[] tiles)
    {
        int size = config.chunkSize;

        int baseWorldX = cc.cx * size;
        int baseWorldY = cc.cy * size;

        int baseLocalX = baseWorldX - originWorldTileX;
        int baseLocalY = baseWorldY - originWorldTileY;

        var bounds = new BoundsInt(baseLocalX, baseLocalY, 0, size, size, 1);
        tilemap.SetTilesBlock(bounds, tiles);
    }

    private void ClearChunkLocal(ChunkCoord cc)
    {
        int size = config.chunkSize;

        int baseWorldX = cc.cx * size;
        int baseWorldY = cc.cy * size;

        int baseLocalX = baseWorldX - originWorldTileX;
        int baseLocalY = baseWorldY - originWorldTileY;

        var empty = new TileBase[size * size];
        var bounds = new BoundsInt(baseLocalX, baseLocalY, 0, size, size, 1);
        tilemap.SetTilesBlock(bounds, empty);
    }

    private static TileBase[] MakeSolidBlock(int size, TileBase tile)
    {
        var arr = new TileBase[size * size];
        for (int i = 0; i < arr.Length; i++) arr[i] = tile;
        return arr;
    }

    private static int FloorDiv(int a, int b)
    {
        int q = a / b;
        int r = a % b;
        if (r != 0 && ((r > 0) != (b > 0))) q--;
        return q;
    }

    private int NextBuildToken(ChunkCoord cc)
    {
        int t = 0;
        buildToken.TryGetValue(cc, out t);
        t++;
        buildToken[cc] = t;
        return t;
    }

    private bool IsTokenCurrent(ChunkCoord cc, int t)
    {
        return buildToken.TryGetValue(cc, out int cur) && cur == t;
    }
}
