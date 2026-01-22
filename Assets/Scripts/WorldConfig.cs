using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(menuName = "World/World Config")]
public class WorldConfig : ScriptableObject
{
    [Header("Tiles")]
    public TileBase grassTile;
    public TileBase waterTile;

    [Header("Map Settings")]
    [Range(0, 20)] public int zoom = 14;
    [Min(1)] public int stepMeters = 10; // for later (slopes/cliffs)

    [Header("Streaming / Chunks")]
    [Min(16)] public int chunkSize = 64;
    [Min(0)] public int activeRadius = 1;

    [Header("Debug / Start Position (lat/lon)")]
    public double startLat = 45.8150;
    public double startLon = 15.9819;
}
