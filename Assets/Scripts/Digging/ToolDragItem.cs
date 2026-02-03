using UnityEngine;
using UnityEngine.EventSystems;

namespace Digging
{
    [RequireComponent(typeof(CanvasGroup))]
    public class ToolDragItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public ToolData toolData;

        private Canvas _rootCanvas;
        private CanvasGroup _cg;
        private RectTransform _rect;
        private Transform _originalParent;
        private Vector2 _originalAnchoredPos;

        private void Awake()
        {
            _cg = GetComponent<CanvasGroup>();
            _rect = GetComponent<RectTransform>();
            _rootCanvas = GetComponentInParent<Canvas>();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _originalParent = transform.parent;
            _originalAnchoredPos = _rect.anchoredPosition;

            transform.SetParent(_rootCanvas.transform, true);

            _cg.blocksRaycasts = false;
            _cg.alpha = 0.85f;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_rootCanvas == null) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)_rootCanvas.transform,
                eventData.position,
                eventData.pressEventCamera,
                out var localPos
            );

            _rect.anchoredPosition = localPos;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            transform.SetParent(_originalParent, true);
            _rect.anchoredPosition = _originalAnchoredPos;

            _cg.blocksRaycasts = true;
            _cg.alpha = 1f;
        }
    }
}
