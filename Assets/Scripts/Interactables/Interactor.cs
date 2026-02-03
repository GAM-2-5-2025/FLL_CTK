using UnityEngine;
using UnityEngine.Tilemaps;

public class ChestInteractor : MonoBehaviour
{
    [Header("Refs")]
    public PlayerMovement playerMovement;
    public ExclamationMarkerController marker;
    public Tilemap interactableTilemap;

    private void OnEnable()
    {
        if (playerMovement != null)
            playerMovement.InteractPressed += OnInteract;
    }

    private void OnDisable()
    {
        if (playerMovement != null)
            playerMovement.InteractPressed -= OnInteract;
    }

    private void OnInteract()
    {
        if (marker == null || interactableTilemap == null) return;

        if (!marker.HasTarget) return;

        Vector3Int cell = marker.TargetCell;
        Vector3 world = interactableTilemap.GetCellCenterWorld(cell);

        Debug.Log($"INTERACT! Chest at cell={cell}, world={world}");
    }
}
