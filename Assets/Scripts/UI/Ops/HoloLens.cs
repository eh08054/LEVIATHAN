using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The title's hologram lens (2026-12-23, mock-up Tools/Mockups/03_title/room_title_holo.html): around the pointer the
    // window's picture turns into LEVIATHAN's view of it (UiKit4/title_holo, made from the same picture by
    // Tools/Art/title_holo.py). UI Toolkit has no soft mask, so the lens is a disc mesh drawn with the hologram texture:
    // each vertex takes the hologram's pixel at the place the picture shows there, and the outer rings fade to clear.
    // It lives inside the drifting background (rmt-bg) and fills it, so it scales and moves with the picture; the
    // picture's scale-and-crop is repeated here to find the texture coordinates.
    public class HoloLens : VisualElement
    {
        const int Segments = 72;
        // radius fractions and their opacity: solid to 45 %, half at 70 %, clear at the rim (the mock-up's mask)
        static readonly float[] RingAt = { 0.45f, 0.7f, 1f };
        static readonly float[] RingAlpha = { 1f, 0.5f, 0f };

        readonly Texture2D texture;
        Vector2 centre;
        bool shown;
        public float ScreenRadius = 130f;

        public HoloLens(Texture2D texture)
        {
            this.texture = texture;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            generateVisualContent += Draw;
        }

        // world (panel) position of the pointer; null hides the lens
        public void Place(Vector2? world)
        {
            shown = world.HasValue;
            if (shown)
                centre = this.WorldToLocal(world.Value);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext mgc)
        {
            var rect = contentRect;
            if (!shown || texture == null || rect.width < 1 || rect.height < 1)
                return;
            // the lens keeps its size on screen while the background scales
            float scale = worldBound.width / rect.width;
            float r = ScreenRadius / Mathf.Max(scale, 0.01f);
            // scale-and-crop: the picture covers the rect, centred
            float s = Mathf.Max(rect.width / texture.width, rect.height / texture.height);
            float dw = texture.width * s, dh = texture.height * s;
            float ox = (rect.width - dw) * 0.5f, oy = (rect.height - dh) * 0.5f;

            int rings = RingAt.Length;
            var mesh = mgc.Allocate(1 + rings * Segments, Segments * 3 + (rings - 1) * Segments * 6, texture);
            Vertex V(Vector2 p, float alpha)
            {
                float u = Mathf.Clamp01((p.x - ox) / dw), v = Mathf.Clamp01(1f - (p.y - oy) / dh);
                return new Vertex
                {
                    position = new Vector3(p.x, p.y, Vertex.nearZ),
                    tint = new Color(1f, 1f, 1f, alpha),
                    uv = new Vector2(u, v),
                };
            }
            mesh.SetNextVertex(V(centre, 1f));
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < Segments; i++)
                {
                    float a = i * Mathf.PI * 2f / Segments;
                    mesh.SetNextVertex(V(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * RingAt[k], RingAlpha[k]));
                }
            // UI Toolkit wants clockwise triangles on screen (y down: centre, angle i, angle i + 1)
            for (int i = 0; i < Segments; i++)
            {
                int j = (i + 1) % Segments;
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(1 + i));
                mesh.SetNextIndex((ushort)(1 + j));
            }
            for (int k = 0; k + 1 < rings; k++)
                for (int i = 0; i < Segments; i++)
                {
                    int j = (i + 1) % Segments;
                    ushort a0 = (ushort)(1 + k * Segments + i), a1 = (ushort)(1 + k * Segments + j);
                    ushort b0 = (ushort)(1 + (k + 1) * Segments + i), b1 = (ushort)(1 + (k + 1) * Segments + j);
                    mesh.SetNextIndex(a0); mesh.SetNextIndex(b1); mesh.SetNextIndex(a1);
                    mesh.SetNextIndex(a0); mesh.SetNextIndex(b0); mesh.SetNextIndex(b1);
                }
        }
    }
}
