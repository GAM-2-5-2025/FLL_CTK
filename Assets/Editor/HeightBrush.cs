// FILE 1 (must be in an Editor folder):
// Assets/Editor/HeightBrush.cs

using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEditor.Tilemaps;

// This attribute is what makes the brush show up in the Tile Palette brush dropdown.
[CustomGridBrush(false, true, true, "Height Brush")]
public class HeightBrush : GridBrush
{
    public int Height = 0;

    private TileHeightMap FindHeightMap(GameObject brushTarget)
    {
        if (brushTarget == null) return null;
        return brushTarget.GetComponentInParent<TileHeightMap>();
    }

    public override void Paint(GridLayout grid, GameObject brushTarget, Vector3Int position)
    {
        base.Paint(grid, brushTarget, position);

        var hm = FindHeightMap(brushTarget);
        if (hm == null) return;

        hm.SetHeight(position, Height);
        RefreshAround(brushTarget, position);
    }

    public override void Erase(GridLayout grid, GameObject brushTarget, Vector3Int position)
    {
        base.Erase(grid, brushTarget, position);

        var hm = FindHeightMap(brushTarget);
        if (hm == null) return;

        hm.ClearHeight(position);
        RefreshAround(brushTarget, position);
    }

    public override void BoxFill(GridLayout grid, GameObject brushTarget, BoundsInt bounds)
    {
        base.BoxFill(grid, brushTarget, bounds);

        var hm = FindHeightMap(brushTarget);
        if (hm == null) return;

        foreach (var p in bounds.allPositionsWithin)
            hm.SetHeight(p, Height);

        RefreshBounds(brushTarget, bounds);
    }

    public override void BoxErase(GridLayout grid, GameObject brushTarget, BoundsInt bounds)
    {
        base.BoxErase(grid, brushTarget, bounds);

        var hm = FindHeightMap(brushTarget);
        if (hm == null) return;

        foreach (var p in bounds.allPositionsWithin)
            hm.ClearHeight(p);

        RefreshBounds(brushTarget, bounds);
    }

    private void RefreshAround(GameObject target, Vector3Int cell)
    {
        var tm = target ? target.GetComponent<Tilemap>() : null;
        if (tm == null) return;

        tm.RefreshTile(cell);
        tm.RefreshTile(cell + Vector3Int.up);
        tm.RefreshTile(cell + Vector3Int.down);
        tm.RefreshTile(cell + Vector3Int.left);
        tm.RefreshTile(cell + Vector3Int.right);
    }

    private void RefreshBounds(GameObject target, BoundsInt bounds)
    {
        var tm = target ? target.GetComponent<Tilemap>() : null;
        if (tm == null) return;

        var padded = new BoundsInt(bounds.position - Vector3Int.one,
                                  bounds.size + new Vector3Int(2, 2, 1));

        foreach (var p in padded.allPositionsWithin)
            tm.RefreshTile(p);
    }
}
