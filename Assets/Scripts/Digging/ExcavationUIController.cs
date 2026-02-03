using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using TMPro;

namespace Digging
{
    public class ExcavationUIController : MonoBehaviour
    {
        [Header("UI")]
        public GameObject panelRoot;
        public DigAreaDropTarget digArea;
        public Button closeButton;
        public TextMeshProUGUI statusText; // optional

        [Header("Refs")]
        public MonoBehaviour playerMovementToDisable; // stavi PlayerMovement komponentu ovdje

        public ToolData HeldTool { get; private set; }

        private readonly Dictionary<Vector3Int, SoilState> _states = new();

        private Tilemap _currentTilemap;
        private Vector3Int _currentCell;
        private bool _isOpen;

        private void Awake()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
            if (closeButton != null) closeButton.onClick.AddListener(Close);

            if (digArea != null)
                digArea.OnToolUsed += HandleToolUsed;
        }

        public void SetHeldTool(ToolData tool) => HeldTool = tool;
        public void ClearHeldTool(ToolData tool)
        {
            if (HeldTool == tool) HeldTool = null;
        }
        public void ForceClearHeldTool() => HeldTool = null;


        public void Open(Tilemap tilemap, Vector3Int cell)
        {
            _currentTilemap = tilemap;
            _currentCell = cell;

            if (!_states.TryGetValue(cell, out var state))
            {
                state = new SoilState { hardness = 5, depth = 0, revealed = false };
                _states[cell] = state;
            }

            _isOpen = true;
            if (panelRoot != null) panelRoot.SetActive(true);

            if (playerMovementToDisable != null) playerMovementToDisable.enabled = false;

            if (digArea != null) digArea.Bind(state);

            RefreshStatus();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;

            if (panelRoot != null) panelRoot.SetActive(false);

            if (playerMovementToDisable != null) playerMovementToDisable.enabled = true;

            ApplyResultToWorld(_currentTilemap, _currentCell, _states[_currentCell]);
        }

        private void HandleToolUsed(ToolData tool)
        {
            RefreshStatus();
            var s = _states[_currentCell];

            if (s.depth >= 10 && s.hardness <= 0)
                s.revealed = true;

            RefreshStatus();
        }

        private void RefreshStatus()
        {
            if (statusText == null) return;
            var s = _states[_currentCell];
            statusText.text = $"Hardness: {s.hardness}\nDepth: {s.depth}\nRevealed: {s.revealed}";
        }

        private void ApplyResultToWorld(Tilemap tilemap, Vector3Int cell, SoilState state)
        {
            if (tilemap == null) return;
            Debug.Log($"Excavation done at {cell}: hardness={state.hardness}, depth={state.depth}, revealed={state.revealed}");
        }
    }

    [System.Serializable]
    public class SoilState
    {
        public float hardness;  // float
        public float depth;     // može i int, ali float daje finiji feeling
        public bool revealed;
    }

}
