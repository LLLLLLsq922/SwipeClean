using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace SwipeClean.UI
{
    internal sealed class PrototypeHaptics
    {
        private const string PreferenceKey = "SwipeClean.HapticsEnabled";
        private const double MinimumPulseInterval = 0.11;
        private double _lastWipe = double.NegativeInfinity;
        private volatile bool _enabled = true;
        private volatile bool _active;
        private volatile int _generation;

        public bool IsAvailable { get; private set; }
        public bool Enabled => _enabled;

        public void Load()
        {
            _enabled = PlayerPrefs.GetInt(PreferenceKey, 1) != 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var vibrator = AndroidApplication.currentActivity?.Call<AndroidJavaObject>("getSystemService", "vibrator");
                IsAvailable = vibrator != null && vibrator.Call<bool>("hasVibrator");
            }
            catch (AndroidJavaException)
            {
                IsAvailable = false;
            }
#endif
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            PlayerPrefs.SetInt(PreferenceKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetActive(bool active)
        {
            _generation++;
            _active = active;
        }

        public void TryWipe(double now)
        {
            if (now - _lastWipe < MinimumPulseInterval)
            {
                return;
            }

            _lastWipe = now;
            Play(SystemPulse.Wipe);
        }

        public void Detach() => Play(SystemPulse.Detach);
        public void Finish() => Play(SystemPulse.Finish);

        private enum SystemPulse
        {
            Wipe,
            Detach,
            Finish
        }

        private void Play(SystemPulse pulse)
        {
            if (!_enabled || !_active || !IsAvailable)
            {
                return;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            var generation = _generation;
            AndroidApplication.InvokeOnUIThread(() =>
            {
                if (!_enabled || !_active || _generation != generation)
                {
                    return;
                }

                try
                {
                    var activity = AndroidApplication.currentActivity;
                    if (activity == null || activity.Call<bool>("isFinishing"))
                    {
                        return;
                    }

                    using var window = activity.Call<AndroidJavaObject>("getWindow");
                    using var view = window?.Call<AndroidJavaObject>("getDecorView");
                    using var version = new AndroidJavaClass("android.os.Build$VERSION");
                    var sdk = version.GetStatic<int>("SDK_INT");
                    const int clockTick = 4;
                    const int contextClick = 6;
                    const int confirm = 16;
                    var kind = pulse == SystemPulse.Wipe ? clockTick :
                        pulse == SystemPulse.Finish && sdk >= 30 ? confirm : contextClick;
                    view?.Call<bool>("performHapticFeedback", kind);
                }
                catch (AndroidJavaException)
                {
                    // A departing Activity or device without the effect may skip feedback.
                }
            });
#endif
        }
    }
}
