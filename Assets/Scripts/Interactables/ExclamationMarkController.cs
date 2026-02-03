using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

public class ExclamationMarkerController : MonoBehaviour
{
    [Header("Refs")]
    public Transform player;
    public Tilemap interactableTilemap;
    public TileBase[] diggableTiles;


    [Header("Detection")]
    public float showRadiusTiles = 3.0f;
    public float heightOffset = 0.7f;

    [Header("Bobbing")]
    public float bobAmplitude = 0.12f;
    public float bobSpeed = 2.0f;

    [Header("Visual")]
    public SpriteRenderer spriteRenderer;

    public bool HasTarget => _hasTarget;
    public Vector3Int TargetCell => _targetCell;

    private bool _visible;
    private bool _hasTarget;
    private Vector3Int _targetCell;
    private Vector3 _baseWorldPos;

    private void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) spriteRenderer.enabled = false;
    }

    private void Update()
    {
        if (player == null || interactableTilemap == null || diggableTiles == null || spriteRenderer == null)
        {
            _hasTarget = false;
            SetVisible(false);
            return;
        }

        Vector3Int playerCell = interactableTilemap.WorldToCell(player.position);

        int r = Mathf.CeilToInt(showRadiusTiles);
        float bestDistSq = float.PositiveInfinity;
        Vector3Int bestCell = default;
        bool found = false;

        for (int dy = -r; dy <= r; dy++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                float dTileSq = dx * dx + dy * dy;
                if (dTileSq > showRadiusTiles * showRadiusTiles) continue;

                Vector3Int c = new Vector3Int(playerCell.x + dx, playerCell.y + dy, 0);

                if (!diggableTiles.Contains(interactableTilemap.GetTile(c))) continue;

                Vector3 worldCenter = interactableTilemap.GetCellCenterWorld(c);
                float distSq = (worldCenter - player.position).sqrMagnitude;

                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestCell = c;
                    found = true;
                }
            }
        }

        if (!found)
        {
            _hasTarget = false;
            SetVisible(false);
            return;
        }

        _hasTarget = true;
        _targetCell = bestCell;

        Vector3 chestCenter = interactableTilemap.GetCellCenterWorld(bestCell);
        _baseWorldPos = new Vector3(chestCenter.x, chestCenter.y + heightOffset, transform.position.z);

        SetVisible(true);

        float bob = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        transform.position = _baseWorldPos + new Vector3(0f, bob, 0f);
    }

    private void SetVisible(bool v)
    {
        if (_visible == v) return;
        _visible = v;
        spriteRenderer.enabled = v;
    }
}
