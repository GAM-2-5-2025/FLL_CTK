using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(menuName = "World/World Config")]
public class WorldConfig : ScriptableObject
{
    [Header("Tiles")]
    public TileBase grassTile;
    public TileBase waterTile;
    public TileBase[] coastByMask = new TileBase[16];

    [Header("Water Decorations")]
    [Tooltip("3 dekor tilea za vodu (npr. pjena, kamenčići, alge...).")]
    public TileBase[] waterDecorTiles = new TileBase[3];

    [Range(0f, 1f)]
    [Tooltip("Kolika je šansa da water tile postane dekor. Npr 0.03 = 3%.")]
    public float waterDecorChance = 0.03f;

    [Tooltip("Seed za deterministički raspored dekoracija.")]
    public int waterDecorSeed = 1337;

    [Header("Map Settings")]
    [Range(0, 20)] public int zoom = 14;
    [Min(1)] public int stepMeters = 10; // for later (slopes/cliffs)

    [Header("Streaming / Chunks")]
    [Min(16)] public int chunkSize = 64;
    [Min(0)] public int activeRadius = 1;

    [Header("Debug / Start Position (lat/lon)")]
    public double startLat = 45.8150;
    public double startLon = 15.9819;

    [Header("Land Decorations")]
    public TileBase[] landDecorTiles = new TileBase[3];
    [Range(0f, 1f)] public float landDecorChance = 0.03f;
    public int landDecorSeed = 4242;

}
