using UnityEngine;
using UnityEngine.UI;

namespace SwipeClean.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class CompletionPolish : MaskableGraphic
    {
        private float _progress;
        private bool _reducedMotion;
        private AudioSource _audio;
        private AudioClip _chime;

        public void Present(float progress, bool reducedMotion)
        {
            _progress = progress;
            _reducedMotion = reducedMotion;
            SetVerticesDirty();
        }

        public void PlayChime()
        {
            const int rate = 22050;
            var samples = new float[rate / 2];
            for (var i = 0; i < samples.Length; i++)
            {
                var time = i / (float)rate;
                samples[i] = Note(time, 659.25f) + 0.78f * Note(time - 0.095f, 880f);
            }

            _chime = AudioClip.Create("Glass polish chime", samples.Length, 1, rate, false);
            _chime.SetData(samples, 0);
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audio.PlayOneShot(_chime, 0.55f);
        }

        public void StopChime() => _audio?.Stop();

        private static float Note(float time, float frequency)
        {
            if (time < 0f)
            {
                return 0f;
            }

            var envelope = Mathf.Clamp01(time / 0.014f) * Mathf.Exp(-time * 13f);
            var phase = time * frequency * 2f * Mathf.PI;
            return envelope * (Mathf.Sin(phase) * 0.40f + Mathf.Sin(phase * 2f) * 0.08f);
        }

        protected override void OnDestroy()
        {
            if (_chime != null)
            {
                Destroy(_chime);
            }
            base.OnDestroy();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var glow = new Color(0.82f, 1f, 0.95f, _reducedMotion ? 0.22f * _progress : 0.14f * Mathf.Sin(_progress * Mathf.PI));
            Quad(mesh, rect.xMin, rect.xMax, rect.xMin, rect.xMax, glow, glow);
            if (_reducedMotion)
            {
                return;
            }

            var width = rect.width * 0.16f;
            var bottom = rect.xMin + rect.width * Mathf.Lerp(-0.73f, 1.1f, _progress);
            var top = bottom + rect.width * 0.46f;
            var light = new Color(0.88f, 1f, 0.97f, 0.68f);
            var clear = new Color(light.r, light.g, light.b, 0f);
            Quad(mesh, bottom - width, bottom, top - width, top, clear, light);
            Quad(mesh, bottom, bottom + width, top, top + width, light, clear);
        }

        private void Quad(VertexHelper mesh, float bottomLeft, float bottomRight, float topLeft, float topRight,
            Color left, Color right)
        {
            var rect = rectTransform.rect;
            var index = mesh.currentVertCount;
            mesh.AddVert(new Vector2(bottomLeft, rect.yMin), left, Vector2.zero);
            mesh.AddVert(new Vector2(bottomRight, rect.yMin), right, Vector2.zero);
            mesh.AddVert(new Vector2(topRight, rect.yMax), right, Vector2.zero);
            mesh.AddVert(new Vector2(topLeft, rect.yMax), left, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }

    internal sealed class LevelComparison : System.IDisposable
    {
        private RenderTexture _before;
        private RenderTexture _after;

        public void CaptureBefore(RenderTexture surface) => _before = Capture(surface, "Before wipe");
        public void CaptureAfter(RenderTexture surface) => _after = Capture(surface, "After wipe");
        public RenderTexture Before => _before;
        public RenderTexture After => _after;

        private static RenderTexture Capture(RenderTexture source, string label)
        {
            var snapshot = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = label,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var active = RenderTexture.active;
            Graphics.Blit(source, snapshot);
            RenderTexture.active = active;
            return snapshot;
        }

        public void Dispose()
        {
            Release(_before);
            Release(_after);
            _before = null;
            _after = null;
        }

        private static void Release(RenderTexture texture)
        {
            if (texture != null)
            {
                Object.Destroy(texture);
            }
        }
    }
}
