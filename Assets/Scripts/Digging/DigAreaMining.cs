using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Digging
{
    public class DigAreaMining : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("Refs")]
        public ExcavationUIController ui;
        public RawImage maskLayer;
        public DigAreaDropTarget digLogic;

        [Header("Input System")]
        public InputActionReference point;      // <Pointer>/position
        public InputActionReference rightClick; // <Mouse>/rightButton

        [Header("Resolution")]
        public int baseTextureSize = 256;
        public int pixelSize = 2; // 2 => 128x128 mask, veći “pixeli”

        private bool _over;
        private Texture2D _maskTex;
        private float _accum;

        private Canvas _canvas;
        private Camera _uiCam;
        private RectTransform _targetRect;

        private int TexSize => Mathf.Max(8, baseTextureSize / Mathf.Max(1, pixelSize));

        private void Awake()
        {
            if (ui == null) ui = GetComponentInParent<ExcavationUIController>();
            if (digLogic == null) digLogic = GetComponentInChildren<DigAreaDropTarget>();

            _canvas = GetComponentInParent<Canvas>();
            _uiCam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? _canvas.worldCamera
                : null;

            _targetRect = (maskLayer != null) ? maskLayer.rectTransform : (RectTransform)transform;

            InitMask();
        }

        private void OnEnable()
        {
            if (point != null) point.action.Enable();

            if (rightClick != null)
            {
                rightClick.action.Enable();
                rightClick.action.performed += OnRightClickPerformed; // za pickaxe burst
            }

            if (_maskTex == null) InitMask();
        }

        private void OnDisable()
        {
            if (rightClick != null)
            {
                rightClick.action.performed -= OnRightClickPerformed;
                rightClick.action.Disable();
            }

            if (point != null) point.action.Disable();
        }

        public void OnPointerEnter(PointerEventData eventData) => _over = true;
        public void OnPointerExit(PointerEventData eventData) => _over = false;

        private void InitMask()
        {
            if (maskLayer == null) return;

            int size = TexSize;

            _maskTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _maskTex.filterMode = FilterMode.Point;

            var fill = new Color32(255, 255, 255, 255);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = fill;

            _maskTex.SetPixels32(pixels);
            _maskTex.Apply(false);

            maskLayer.texture = _maskTex;
        }

        private void Update()
        {
            if (!_over) return;
            if (ui == null) return;

            var tool = ui.HeldTool;
            if (tool == null) return;

            // Continuous: drži RMB + drag
            if (tool.mode == ToolMode.Continuous)
            {
                if (rightClick == null || !rightClick.action.IsPressed()) return;
                if (!TryGetUV(out var uv)) return;

                float tps = Mathf.Max(1f, tool.ticksPerSecond);
                _accum += Time.unscaledDeltaTime;
                float tick = 1f / tps;

                while (_accum >= tick)
                {
                    _accum -= tick;
                    float hardness = digLogic != null ? digLogic.CurrentHardness : 1f;
                    EraseAtUV(uv, tool, hardness);

                    if (digLogic != null) digLogic.UseToolExternally(tool);
                }
            }
        }

        // Burst pickaxe: RMB click -> jednom izbriše veći krug
        private void OnRightClickPerformed(InputAction.CallbackContext ctx)
        {
            if (!_over) return;
            if (ui == null) return;

            var tool = ui.HeldTool;
            if (tool == null) return;
            if (tool.mode != ToolMode.BurstOnRightClick) return;

            if (!TryGetUV(out var uv)) return;

            float hardness = digLogic != null ? digLogic.CurrentHardness : 1f;
            EraseAtUV(uv, tool, hardness);


            // Gameplay tick: možeš napravit više tickova ako želiš “jači udar”
            if (digLogic != null)
            {
                digLogic.UseToolExternally(tool);
                // npr jači pickaxe:
                // digLogic.UseToolExternally(tool);
                // digLogic.UseToolExternally(tool);
            }
        }

        private bool TryGetUV(out Vector2 uv)
        {
            uv = default;
            if (point == null || _targetRect == null) return false;

            Vector2 screenPos = point.action.ReadValue<Vector2>();

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _targetRect, screenPos, _uiCam, out var local))
                return false;

            var r = _targetRect.rect;
            float x01 = Mathf.InverseLerp(r.xMin, r.xMax, local.x);
            float y01 = Mathf.InverseLerp(r.yMin, r.yMax, local.y);

            if (x01 < 0f || x01 > 1f || y01 < 0f || y01 > 1f) return false;

            uv = new Vector2(x01, y01);
            return true;
        }

        private void EraseAtUV(Vector2 uv, ToolData tool, float hardness)
        {
            if (_maskTex == null || tool == null) return;

            int w = _maskTex.width;
            int h = _maskTex.height;

            int cx = Mathf.Clamp(Mathf.FloorToInt(uv.x * w), 0, w - 1);
            int cy = Mathf.Clamp(Mathf.FloorToInt(uv.y * h), 0, h - 1);

            int r = Mathf.CeilToInt(tool.brushRadiusPx);
            int r2 = r * r;

            // BRUSH: probabilistic erase ovisno o hardnessu (samo kad hardness < 1)
            float eraseChance = 1f;

            if (tool.isBrush)
            {
                // hardness >= 1 -> 0% erase
                // hardness = 0.8 -> 20% erase
                // hardness = 0.2 -> 80% erase
                eraseChance = Mathf.Clamp01(1f - hardness);
            }

            for (int y = -r; y <= r; y++)
            {
                int py = cy + y;
                if (py < 0 || py >= h) continue;

                for (int x = -r; x <= r; x++)
                {
                    int px = cx + x;
                    if (px < 0 || px >= w) continue;
                    if (x * x + y * y > r2) continue;

                    // Ako je brush, briši samo dio piksela
                    if (tool.isBrush)
                    {
                        if (eraseChance <= 0f) continue;
                        if (Random.value > eraseChance) continue;
                    }

                    var c = _maskTex.GetPixel(px, py);
                    c.a = 0f;
                    _maskTex.SetPixel(px, py, c);
                }
            }

            _maskTex.Apply(false);
        }

    }
}
