using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace FloodFill.ThreeD
{
    public sealed partial class FloodFillUIState3D
    {
        private static readonly Vector2[] sliderVertices = new Vector2[4];
        private static readonly Vector2[] sliderUVs = new Vector2[4];

        // Image.Filled stretches the entire sprite and ignores its slice borders/PPU.
        // Build a sliced mesh inside the current filled extent, keeping fillAmount authoritative.
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || uiType != UIType.Slider || !sliderOverridePixelsPerUnit) return;
            var image = graphic as Image;
            if (image == null || image.type != Image.Type.Filled ||
                image.fillMethod != Image.FillMethod.Horizontal && image.fillMethod != Image.FillMethod.Vertical) return;
            var sprite = image.overrideSprite;
            if (sprite == null || sprite.border.sqrMagnitude == 0) return;

            mesh.Clear();
            if (image.fillAmount < .001f) return;
            Rect rect = image.GetPixelAdjustedRect();
            if (image.fillMethod == Image.FillMethod.Horizontal)
            {
                float width = rect.width * image.fillAmount;
                if (image.fillOrigin == 1) rect.x += rect.width - width;
                rect.width = width;
            }
            else
            {
                float height = rect.height * image.fillAmount;
                if (image.fillOrigin == 1) rect.y += rect.height - height;
                rect.height = height;
            }
            if (rect.width <= 0 || rect.height <= 0) return;

            float ppu = Mathf.Max(.01f, image.pixelsPerUnit * Mathf.Max(.01f, sliderPixelsPerUnitMultiplier));
            Vector4 border = sprite.border / ppu;
            Vector4 padding = DataUtility.GetPadding(sprite) / ppu;
            Vector4 outer = DataUtility.GetOuterUV(sprite), inner = DataUtility.GetInnerUV(sprite);
            // Slice only along the progress axis. Keeping the cross-axis gradient intact
            // avoids collapsing a thin bar's center when its sprite has large glow borders.
            if (image.fillMethod == Image.FillMethod.Horizontal)
            {
                border.y = border.w = padding.y = padding.w = 0;
                inner.y = outer.y; inner.w = outer.w;
            }
            else
            {
                border.x = border.z = padding.x = padding.z = 0;
                inner.x = outer.x; inner.z = outer.z;
            }
            float scaleX = border.x + border.z > rect.width ? rect.width / (border.x + border.z) : 1;
            float scaleY = border.y + border.w > rect.height ? rect.height / (border.y + border.w) : 1;
            border.x *= scaleX; border.z *= scaleX;
            border.y *= scaleY; border.w *= scaleY;
            padding.x *= scaleX; padding.z *= scaleX;
            padding.y *= scaleY; padding.w *= scaleY;
            sliderVertices[0] = new Vector2(rect.x + padding.x, rect.y + padding.y);
            sliderVertices[1] = new Vector2(rect.x + border.x, rect.y + border.y);
            sliderVertices[2] = new Vector2(rect.xMax - border.z, rect.yMax - border.w);
            sliderVertices[3] = new Vector2(rect.xMax - padding.z, rect.yMax - padding.w);
            sliderUVs[0] = new Vector2(outer.x, outer.y);
            sliderUVs[1] = new Vector2(inner.x, inner.y);
            sliderUVs[2] = new Vector2(inner.z, inner.w);
            sliderUVs[3] = new Vector2(outer.z, outer.w);
            Color32 color = image.color;
            for (int x = 0; x < 3; x++) for (int y = 0; y < 3; y++)
            {
                if (!image.fillCenter && x == 1 && y == 1) continue;
                float left = sliderVertices[x].x, right = sliderVertices[x + 1].x;
                float bottom = sliderVertices[y].y, top = sliderVertices[y + 1].y;
                if (right <= left || top <= bottom) continue;
                int index = mesh.currentVertCount;
                mesh.AddVert(new Vector3(left, bottom), color, new Vector2(sliderUVs[x].x, sliderUVs[y].y));
                mesh.AddVert(new Vector3(left, top), color, new Vector2(sliderUVs[x].x, sliderUVs[y + 1].y));
                mesh.AddVert(new Vector3(right, top), color, new Vector2(sliderUVs[x + 1].x, sliderUVs[y + 1].y));
                mesh.AddVert(new Vector3(right, bottom), color, new Vector2(sliderUVs[x + 1].x, sliderUVs[y].y));
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index + 2, index + 3, index);
            }
        }
    }
}
