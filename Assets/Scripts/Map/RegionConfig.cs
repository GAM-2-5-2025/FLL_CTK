using UnityEngine;

[CreateAssetMenu(menuName = "World/Region Config", fileName = "RegionConfig")]
public class RegionConfig : ScriptableObject
{
    [Header("Slippy zoom")]
    public int zoom = 14;

    [Header("Region size in SLIPPY tiles")]
    [Tooltip("If zoom=14 and regionSizeSlippyTiles=16 => 1024x1024 regions total.")]
    public int regionSizeSlippyTiles = 16;

    [Header("Spawn inside region")]
    [Tooltip("Spawn player at region center on region change.")]
    public bool spawnAtCenter = true;

    [Tooltip("If spawnAtCenter=false, spawn here in local game tiles within region.")]
    public Vector2Int spawnLocalTile = new Vector2Int(0, 0);

    [Header("Debug start (optional)")]
    public double startLat = 45.8150;   // Zagreb
    public double startLon = 15.9819;
}
