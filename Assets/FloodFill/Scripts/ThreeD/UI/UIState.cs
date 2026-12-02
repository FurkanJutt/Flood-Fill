using UnityEngine;
using UnityEngine.UI;

namespace FloodFill.ThreeD
{
    /// <summary>Authored state visuals with optional per-state dimensions.</summary>
    [RequireComponent(typeof(Image))]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodFillUIState3D")]
    public sealed partial class UIState : BaseMeshEffect
    {
        public enum UIType { Button = 0, Slider = 1 }
        public UIType uiType = UIType.Button;
        public bool sliderOverridePixelsPerUnit;
        [Min(0.01f)] public float sliderPixelsPerUnitMultiplier = 1f;
        public Sprite normalSprite;
        public bool normalOverrideSize;
        public Vector2 normalSize = new Vector2(100, 100);
        public bool normalOverridePixelsPerUnit;
        [Min(0.01f)] public float normalPixelsPerUnitMultiplier = 1f;
        public Sprite selectedSprite;
        public bool selectedOverrideSize;
        public Vector2 selectedSize = new Vector2(100, 100);
        public bool selectedOverridePixelsPerUnit;
        [Min(0.01f)] public float selectedPixelsPerUnitMultiplier = 1f;
        public Color normalColor = Color.white;
        public Color selectedColor = Color.white;
        public Sprite disabledSprite;
        public Color disabledColor = Color.white;
        private bool selectedState;
        private bool sizeOverridden;
        private Vector2 originalSizeDelta;
        private bool pixelsPerUnitOverridden;
        private float originalPixelsPerUnitMultiplier;
        private bool imageTypeOverridden;
        private Image.Type originalImageType;

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            var rect = (RectTransform)transform;
            normalSize = selectedSize = rect.rect.size;
            normalPixelsPerUnitMultiplier = selectedPixelsPerUnitMultiplier = GetComponent<Image>().pixelsPerUnitMultiplier;
            sliderPixelsPerUnitMultiplier = GetComponent<Image>().pixelsPerUnitMultiplier;
        }
#endif

        protected override void OnEnable()
        {
            base.OnEnable();
            if (uiType == UIType.Slider) Apply(false);
        }

        public void SwapSprite()
        {
            var image = GetComponent<Image>();
            bool selected = normalSprite != selectedSprite ? image.sprite == selectedSprite : selectedState;
            Apply(!selected);
        }

        public void Apply(bool selected) => ApplyState(selected, false);

        public void ApplyState(bool selected, bool disabled)
        {
            if (uiType == UIType.Slider)
            {
                ApplyPixelsPerUnit(GetComponent<Image>(), sliderOverridePixelsPerUnit, sliderPixelsPerUnitMultiplier);
                return;
            }
            if (disabled) selected = false;
            selectedState = selected;
            Image image = GetComponent<Image>();
            image.sprite = disabled && disabledSprite != null ? disabledSprite : selected ? selectedSprite : normalSprite;
            image.color = disabled ? disabledColor : selected ? selectedColor : normalColor;
            bool overridePixels = selected ? selectedOverridePixelsPerUnit : normalOverridePixelsPerUnit;
            ApplyPixelsPerUnit(image, overridePixels, selected ? selectedPixelsPerUnitMultiplier : normalPixelsPerUnitMultiplier);
            var rect = image.rectTransform;
            if (selected ? selectedOverrideSize : normalOverrideSize)
            {
                if (!sizeOverridden) originalSizeDelta = rect.sizeDelta;
                sizeOverridden = true;
                Vector2 size = selected ? selectedSize : normalSize;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(0, size.x));
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(0, size.y));
            }
            else if (sizeOverridden)
            {
                rect.sizeDelta = originalSizeDelta;
                sizeOverridden = false;
            }
        }

        private void ApplyPixelsPerUnit(Image image, bool overridePixels, float multiplier)
        {
            // Simple images ignore the multiplier. Bordered sprites need sliced geometry to show it.
            bool needsSlicing = overridePixels && image.sprite != null && image.sprite.border.sqrMagnitude > 0;
            if (needsSlicing && image.type == Image.Type.Simple)
            {
                originalImageType = image.type;
                imageTypeOverridden = true;
                image.type = Image.Type.Sliced;
            }
            else if (!needsSlicing && imageTypeOverridden)
            {
                image.type = originalImageType;
                imageTypeOverridden = false;
            }
            if (overridePixels)
            {
                if (!pixelsPerUnitOverridden) originalPixelsPerUnitMultiplier = image.pixelsPerUnitMultiplier;
                pixelsPerUnitOverridden = true;
                image.pixelsPerUnitMultiplier = Mathf.Max(0.01f, multiplier);
            }
            else if (pixelsPerUnitOverridden)
            {
                image.pixelsPerUnitMultiplier = originalPixelsPerUnitMultiplier;
                pixelsPerUnitOverridden = false;
            }
        }
    }
}
