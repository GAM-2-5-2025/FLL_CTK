using UnityEngine;
using UnityEngine.Tilemaps;
using Digging;

public class ChestInteractor : MonoBehaviour
{
    [Header("Refs")]
    public PlayerMovement playerMovement;
    public ExclamationMarkerController marker;
    public Tilemap interactableTilemap;

    [Header("UI")]
    public ExcavationUIController excavationUI;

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


        if (marker == null || interactableTilemap == null || excavationUI == null) return;
        if (!marker.HasTarget) return;



        Vector3Int cell = marker.TargetCell;

        // Ovdje možeš provjeriti je li to baš “dirt/sand” tile
        excavationUI.Open(interactableTilemap, cell);
    }
}
