using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Digging
{
    public class ToolHoldItem : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [Header("Refs")]
        public ExcavationUIController ui;
        public ToolData tool;

        [Header("Input System")]
        public InputActionReference leftClick; // UI/LeftClick ili sl.

        private bool _holding;

        private void OnEnable()
        {
            if (leftClick != null) leftClick.action.Enable();
        }

        private void OnDisable()
        {
            if (leftClick != null) leftClick.action.Disable();
            _holding = false;
        }

        private void Update()
        {
            // Ako pustiš LMB van ikone, UI nekad ne dobije PointerUp.
            if (_holding && leftClick != null && !leftClick.action.IsPressed())
            {
                _holding = false;
                if (ui != null) ui.ClearHeldTool(tool);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (ui == null || tool == null) return;

            _holding = true;
            ui.SetHeldTool(tool);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (ui == null || tool == null) return;

            _holding = false;
            ui.ClearHeldTool(tool);
        }
    }
}
