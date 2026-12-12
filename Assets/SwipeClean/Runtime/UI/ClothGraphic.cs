using UnityEngine;
using UnityEngine.UI;

namespace SwipeClean.UI
{
    /// <summary>Draws a folded cloth and, on the glass, the footprint of the active brush.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ClothGraphic : MaskableGraphic
    {
        private bool _showFootprint;
        private bool _showAir;
        private Vector2 _airDirection = Vector2.right;

        public void ShowFootprint()
        {
            _showFootprint = true;
            SetVerticesDirty();
        }

        public void SetAir(bool air, Vector2 direction)
        {
            if (_showAir == air && _airDirection == direction)
            {
                return;
            }
            _showAir = air;
            _airDirection = direction;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_showFootprint)
            {
                var tint = new Color32(185, 255, 241, 201);
                const int segments = 36;
                for (var i = 0; i < segments; i++)
                {
                    var angle = 2f * Mathf.PI * i / segments;
                    var next = 2f * Mathf.PI * (i + 1) / segments;
                    var a = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var b = new Vector2(Mathf.Cos(next), Mathf.Sin(next));
                    Quad(mesh, a, b, b * 0.94f, a * 0.94f, tint);
                }

                if (_showAir)
                {
                    var side = new Vector2(-_airDirection.y, _airDirection.x);
                    var tail = _airDirection * 0.25f;
                    var tip = _airDirection * 0.78f;
                    Quad(mesh, tail - side * 0.045f, tip - side * 0.045f, tip + side * 0.045f, tail + side * 0.045f, tint);
                    Quad(mesh, tip, tip - _airDirection * 0.21f + side * 0.13f,
                        tip - _airDirection * 0.13f, tip - _airDirection * 0.21f - side * 0.13f, tint);
                }
                else
                {
                    // Offset the cloth silhouette so players can see the glass under their finger.
                    DrawFold(mesh, new Vector2(0.53f, 0.36f), 0.46f);
                }
                return;
            }

            DrawFold(mesh, Vector2.zero, 0.90f);
        }

        private void DrawFold(VertexHelper mesh, Vector2 origin, float scale)
        {
            Vector2 At(float x, float y) => origin + scale * new Vector2(x, y);
            Quad(mesh, At(-0.92f, -0.32f), At(0.44f, -0.86f), At(0.97f, 0.21f), At(-0.33f, 0.72f),
                new Color32(22, 87, 83, 245));
            Quad(mesh, At(-0.92f, -0.15f), At(0.44f, -0.69f), At(0.97f, 0.38f), At(-0.33f, 0.89f),
                new Color32(83, 203, 184, 245));
            Quad(mesh, At(-0.92f, -0.15f), At(0.44f, -0.69f), At(0.65f, -0.24f), At(-0.69f, 0.30f),
                new Color32(142, 235, 211, 245));
            Quad(mesh, At(-0.62f, 0.38f), At(0.69f, -0.15f), At(0.72f, -0.07f), At(-0.57f, 0.45f),
                new Color32(197, 255, 240, 240));
        }

        private void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            var rect = rectTransform.rect;
            var half = rect.size * 0.5f;
            Vector2 At(Vector2 point) => rect.center + Vector2.Scale(point, half);
            var index = mesh.currentVertCount;
            mesh.AddVert(At(a), tint, Vector2.zero);
            mesh.AddVert(At(b), tint, Vector2.zero);
            mesh.AddVert(At(c), tint, Vector2.zero);
            mesh.AddVert(At(d), tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
