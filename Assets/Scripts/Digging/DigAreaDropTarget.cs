using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Digging
{
    public class DigAreaDropTarget : MonoBehaviour, IDropHandler, IPointerClickHandler
    {
        public event Action<ToolData> OnToolUsed;

        private SoilState _state;
        public float CurrentHardness => _state != null ? _state.hardness : 1f;


        public void Bind(SoilState state)
        {
            _state = state;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (_state == null) return;

            var dragged = eventData.pointerDrag;
            if (dragged == null) return;

            var toolItem = dragged.GetComponent<ToolDragItem>();
            if (toolItem == null || toolItem.toolData == null) return;

            UseTool(toolItem.toolData);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            // opcionalno: click-to-dig
        }

        private void UseTool(ToolData tool)
        {
            _state.hardness -= tool.removeHardness;
            _state.depth += tool.addDepth;

            if (_state.hardness < 0f) _state.hardness = 0f;


            if (tool.canReveal && _state.depth >= 6 && _state.hardness <= 1)
                _state.revealed = true;

            OnToolUsed?.Invoke(tool);
        }
        public void UseToolExternally(ToolData tool)
        {
            if (_state == null || tool == null) return;
            UseTool(tool);
        }

    }
}
