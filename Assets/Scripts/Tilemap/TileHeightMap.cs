using System.Collections.Generic;
using UnityEngine;

public class TileHeightMap : MonoBehaviour
{
    private readonly Dictionary<Vector3Int, int> heights = new();

    public int DefaultHeight = 0;

    public int GetHeight(Vector3Int cell)
        => heights.TryGetValue(cell, out int h) ? h : DefaultHeight;

    public void SetHeight(Vector3Int cell, int height)
        => heights[cell] = height;

    public void ClearHeight(Vector3Int cell)
        => heights.Remove(cell);
}
