using UnityEngine;

namespace SwipeClean.UI
{
    internal sealed class ClothFeedback : MonoBehaviour
    {
        private ClothGraphic _contact;
        private AudioSource _source;
        private AudioClip _clothClip;
        private AudioClip _airClip;
        private bool _air;
        private float _lastMovement;
        private float _targetVolume;
        private float _targetPitch;

        public void Initialize(ClothGraphic contact, bool allowAir)
        {
            _contact = contact;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 0f;
            _source.volume = 0f;
            _clothClip = CreateLoopClip(false);
            _source.clip = _clothClip;
            if (allowAir)
            {
                _airClip = CreateLoopClip(true);
            }
        }

        public void SetAir(bool air)
        {
            StopContact(immediate: true);
            _air = air;
            _source.clip = air ? _airClip : _clothClip;
        }

        public void ShowContact(Vector2 uv, float radiusUv, Vector2 direction = default)
        {
            var rect = _contact.rectTransform;
            rect.anchorMin = rect.anchorMax = uv;
            var surface = (RectTransform)rect.parent;
            rect.sizeDelta = surface.rect.size * (radiusUv * 2f);
            _contact.SetAir(_air, direction);
            _contact.enabled = true;
        }

        public void Rub(float speed01)
        {
            _lastMovement = Time.unscaledTime;
            _targetVolume = _air ? 0.20f : Mathf.Lerp(0.12f, 0.30f, speed01);
            _targetPitch = Mathf.Lerp(0.80f, 1.23f, speed01);
            if (!_source.isPlaying)
            {
                _source.pitch = _targetPitch;
                _source.Play();
            }
        }

        public void StopContact(bool immediate = false)
        {
            if (_contact != null)
            {
                _contact.enabled = false;
            }

            _targetVolume = 0f;
            if (immediate && _source != null)
            {
                _source.Stop();
                _source.volume = 0f;
            }
        }

        private void Update()
        {
            if (_source == null || !_source.isPlaying)
            {
                return;
            }

            if (Time.unscaledTime - _lastMovement > 0.10f)
            {
                _targetVolume = 0f;
            }

            var blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.06f);
            _source.volume = Mathf.Lerp(_source.volume, _targetVolume, blend);
            _source.pitch = Mathf.Lerp(_source.pitch, _targetPitch, blend);
            if (_targetVolume == 0f && _source.volume < 0.004f)
            {
                _source.Stop();
                _source.volume = 0f;
            }
        }

        private void OnDisable() => StopContact(immediate: true);

        private void OnDestroy()
        {
            if (_clothClip != null)
            {
                Destroy(_clothClip);
            }
            if (_airClip != null)
            {
                Destroy(_airClip);
            }
        }

        private static AudioClip CreateLoopClip(bool air)
        {
            const int sampleRate = 22050;
            const int clipLength = sampleRate * 2;
            const int overlap = 256;
            var noise = new float[clipLength + overlap];
            var random = new System.Random(1457);
            float fast = 0f, slow = 0f;
            for (var i = 0; i < noise.Length; i++)
            {
                var white = (float)(random.NextDouble() * 2d - 1d);
                fast += (white - fast) * 0.23f;
                slow += (white - slow) * 0.028f;
                var rhythm = 0.73f + 0.27f * Mathf.Cos(i * (Mathf.PI * 8f / sampleRate));
                noise[i] = air ? (white - fast) * 0.20f + fast * 0.44f : (fast - slow) * rhythm * 1.45f;
            }

            var samples = new float[clipLength];
            System.Array.Copy(noise, samples, clipLength);
            for (var i = 0; i < overlap; i++)
            {
                samples[i] = Mathf.Lerp(noise[clipLength + i], samples[i], i / (float)(overlap - 1));
            }

            var clip = AudioClip.Create(air ? "Air blower" : "Microfiber on glass", clipLength, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
