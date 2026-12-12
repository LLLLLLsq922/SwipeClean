#if SWIPECLEAN_M1_DIAGNOSTICS
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace SwipeClean.Core
{
    public static class M1DeviceDiagnostics
    {
        public static bool TraceThreshold { get; private set; }
        public static bool InjectReadbackFailure { get; private set; }

        internal static void ApplyLaunchSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var intent = AndroidApplication.currentActivity.Call<AndroidJavaObject>("getIntent");
            var mode = intent.Call<string>("getStringExtra", "swipeCleanM1Mode");
            TraceThreshold = mode == "threshold";
            InjectReadbackFailure = mode == "fallback";
            var requestedFps = intent.Call<int>("getIntExtra", "swipeCleanM1Fps", 60);
            if (requestedFps == 30 || requestedFps == 60 || requestedFps == 120)
                UnityEngine.Application.targetFrameRate = requestedFps;
#endif
            Debug.Log($"[SwipeClean M1 QA] settings fps={UnityEngine.Application.targetFrameRate} " +
                      $"threshold={TraceThreshold} injectFailure={InjectReadbackFailure}");
        }
    }
}
#endif
