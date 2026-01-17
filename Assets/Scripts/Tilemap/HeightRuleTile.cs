using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(menuName = "Tiles/Height Aware Rule Tile")]
public class HeightRuleTile : RuleTile
{
    [Tooltip("If true, this tile only connects to neighbors on the same height.")]
    public bool RequireSameHeight = true;

    // Optional: drag a specific map. If null, it finds one in the scene.
    public TileHeightMap HeightMapOverride;

    private TileHeightMap GetHeightMap()
    {
        if (HeightMapOverride != null) return HeightMapOverride;
        return Object.FindFirstObjectByType<TileHeightMap>();
    }

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        // base sets defaults
        base.GetTileData(position, tilemap, ref tileData);

        if (!RequireSameHeight) return;

        var hm = GetHeightMap();
        if (hm == null) return;

        // Try rules in order, pick first match (like RuleTile usually does)
        for (int i = 0; i < m_TilingRules.Count; i++)
        {
            var rule = m_TilingRules[i];
            if (RuleMatchesHeightAware(rule, position, tilemap, hm))
            {
                ApplyRuleToTileData(rule, ref tileData);
                return;
            }
        }
    }

    private bool RuleMatchesHeightAware(TilingRule rule, Vector3Int center, ITilemap tilemap, TileHeightMap hm)
    {
        int centerH = hm.GetHeight(center);

        for (int n = 0; n < rule.m_Neighbors.Count; n++)
        {
            Vector3Int offset = rule.m_NeighborPositions[n];
            Vector3Int neighborPos = center + offset;

            TileBase neighborTile = tilemap.GetTile(neighborPos);
            int expected = rule.m_Neighbors[n];

            if (!NeighborMatchesHeightAware(expected, neighborTile, neighborPos, centerH, hm))
                return false;
        }

        return true;
    }

    private bool NeighborMatchesHeightAware(int expected, TileBase neighborTile, Vector3Int neighborPos, int centerH, TileHeightMap hm)
    {
        // In 2D Tilemap Extras RuleTile:
        // 0 = DontCare, 1 = This, 2 = NotThis
        const int DONT_CARE = 0;
        const int THIS = 1;
        const int NOT_THIS = 2;

        if (expected == DONT_CARE)
            return true;

        // If neighbor is "same tile" but height differs, we want:
        // - THIS to fail
        // - NOT_THIS to pass
        if (RequireSameHeight && hm != null)
        {
            int neighborH = hm.GetHeight(neighborPos);
            bool sameHeight = (neighborH == centerH);

            // Only relevant when the neighbor is actually "this" tile type/variant.
            // base.RuleMatch handles identity. We'll use it to check if it's "this".
            bool isThisTile = base.RuleMatch(THIS, neighborTile);

            if (isThisTile && !sameHeight)
            {
                if (expected == THIS) return false;
                if (expected == NOT_THIS) return true;
            }

            // If rule expects THIS, require sameHeight too.
            if (expected == THIS)
                return base.RuleMatch(THIS, neighborTile) && sameHeight;
        }

        // Default behavior for everything else
        return base.RuleMatch(expected, neighborTile);
    }

    private void ApplyRuleToTileData(TilingRule rule, ref TileData tileData)
    {
        // Minimal apply (enough for most cliff tiles)
        if (rule.m_Sprites != null && rule.m_Sprites.Length > 0)
            tileData.sprite = rule.m_Sprites[0];

        tileData.gameObject = rule.m_GameObject;
        tileData.colliderType = rule.m_ColliderType;

        tileData.transform = Matrix4x4.identity;
        tileData.flags = TileFlags.LockTransform;
    }
}
