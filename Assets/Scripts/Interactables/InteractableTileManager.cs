using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class InteractableTileManager : MonoBehaviour
{
    [Header("Refs")]
    public ChunkManager chunkManager;
    public Tilemap interactableTilemap;
    public Transform player;

    [Header("Tiles")]
    public TileBase chestTile;

    [Header("Generation")]
    public int seed = 7331;
    [Range(0f, 1f)] public float chunkChance = 0.65f;
    public int maxPerChunk = 3;
    public int attemptsPerChunk = 64;
    public int coastRadius = 2;
    public float minSpacingTiles = 3f;

    // store GLOBAL positions so we can rebuild local positions after recenter
    private readonly Dictionary<ChunkCoord, List<Vector2Int>> globalTilesByChunk = new();

    private void OnEnable()
    {
        if (chunkManager == null) return;
        chunkManager.ChunkBuilt += OnChunkBuilt;
        chunkManager.ChunkUnloaded += OnChunkUnloaded;
        chunkManager.Recentred += OnRecentred;
    }

    private void OnDisable()
    {
        if (chunkManager == null) return;
        chunkManager.ChunkBuilt -= OnChunkBuilt;
        chunkManager.ChunkUnloaded -= OnChunkUnloaded;
        chunkManager.Recentred -= OnRecentred;
    }

    private void OnChunkBuilt(ChunkCoord cc, long baseGlobalUnityX, long baseGlobalUnityY, Dictionary<(int, int), byte[]> maskDict)
    {
        if (interactableTilemap == null || chestTile == null || chunkManager == null) return;
        if (globalTilesByChunk.ContainsKey(cc)) return;

        var rng = new System.Random(HashChunk(seed, cc.cx, cc.cy));
        if (rng.NextDouble() > chunkChance)
        {
            globalTilesByChunk[cc] = new List<Vector2Int>(0);
            return;
        }

        int size = chunkManager.config.chunkSize;
        int target = rng.Next(0, maxPerChunk + 1);
        if (target == 0)
        {
            globalTilesByChunk[cc] = new List<Vector2Int>(0);
            return;
        }

        var chosen = new List<Vector2Int>(target);
        int tries = 0;

        while (chosen.Count < target && tries < attemptsPerChunk)
        {
            tries++;

            int ox = rng.Next(0, size);
            int oy = rng.Next(0, size);

            long gx = baseGlobalUnityX + ox;
            long gy = baseGlobalUnityY + oy;

            if (!SampleIsLand(gx, gy, maskDict)) continue;
            if (!IsInland(gx, gy, maskDict)) continue;

            bool tooClose = false;
            for (int i = 0; i < chosen.Count; i++)
            {
                float dx = chosen[i].x - (float)gx;
                float dy = chosen[i].y - (float)gy;
                if (dx * dx + dy * dy < minSpacingTiles * minSpacingTiles)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            chosen.Add(new Vector2Int((int)gx, (int)gy)); // safe because chunk coords are within int range locally; global may wrap but your world uses manageable zoom
        }

        // place tiles (LOCAL coords in tilemap)
        for (int i = 0; i < chosen.Count; i++)
        {
            Vector3Int local = GlobalToLocalCell(chosen[i]);
            interactableTilemap.SetTile(local, chestTile);
        }

        globalTilesByChunk[cc] = chosen;
    }

    private void OnChunkUnloaded(ChunkCoord cc)
    {
        if (interactableTilemap == null) return;
        if (!globalTilesByChunk.TryGetValue(cc, out var list)) return;

        for (int i = 0; i < list.Count; i++)
        {
            Vector3Int local = GlobalToLocalCell(list[i]);
            interactableTilemap.SetTile(local, null);
        }

        globalTilesByChunk.Remove(cc);
    }

    private void OnRecentred(int deltaLocalTilesX, int deltaLocalTilesY)
    {
        // tilemap cell coords are local, so we must move existing interactable tiles
        if (interactableTilemap == null) return;

        // easiest safe way: clear & re-place all using stored GLOBAL coords
        // (count is small so this is fine)
        interactableTilemap.ClearAllTiles();

        foreach (var kv in globalTilesByChunk)
        {
            var list = kv.Value;
            for (int i = 0; i < list.Count; i++)
            {
                Vector3Int local = GlobalToLocalCell(list[i]);
                interactableTilemap.SetTile(local, chestTile);
            }
        }
    }

    private Vector3Int GlobalToLocalCell(Vector2Int globalTile)
    {
        long lx = (long)globalTile.x - chunkManager.DrawOriginGlobalX;
        long ly = (long)globalTile.y - chunkManager.DrawOriginGlobalY;
        return new Vector3Int((int)lx, (int)ly, 0);
    }

    private bool IsInland(long gx, long gy, Dictionary<(int, int), byte[]> maskDict)
    {
        for (int dy = -coastRadius; dy <= coastRadius; dy++)
            for (int dx = -coastRadius; dx <= coastRadius; dx++)
                if (!SampleIsLand(gx + dx, gy + dy, maskDict))
                    return false;

        return true;
    }

    private bool SampleIsLand(long globalUnityX, long globalUnityY, Dictionary<(int, int), byte[]> maskDict)
    {
        // same mapping as ChunkManager
        long worldTiles = 1L << chunkManager.config.zoom;
        long worldPxSize = 256L * worldTiles;

        long pxX = Mod(globalUnityX, worldPxSize);
        long topDown = (worldPxSize - 1) - globalUnityY;
        long pxY = System.Math.Clamp(topDown, 0, worldPxSize - 1);

        int tx = (int)Mod(FloorDivLong(pxX, 256), worldTiles);
        int ty = (int)System.Math.Clamp(FloorDivLong(pxY, 256), 0, worldTiles - 1);

        int inX = (int)(pxX - (long)tx * 256);
        int inY = (int)(pxY - (long)ty * 256);

        inX = Mathf.Clamp(inX, 0, 255);
        inY = Mathf.Clamp(inY, 0, 255);

        if (maskDict.TryGetValue((tx, ty), out var mask))
        {
            byte v = mask[inY * 256 + inX];
            return v >= chunkManager.landThreshold;
        }

        return false;
    }

    private static int HashChunk(int seed, int cx, int cy)
    {
        unchecked
        {
            int h = 17;
            h = h * 31 + seed;
            h = h * 31 + cx;
            h = h * 31 + cy;
            h ^= (int)0x9E3779B9;
            h *= (int)0x85EBCA6B;
            h ^= (h >> 13);
            return h;
        }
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
}
