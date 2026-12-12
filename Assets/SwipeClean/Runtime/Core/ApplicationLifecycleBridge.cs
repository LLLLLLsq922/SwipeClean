using UnityEngine;

namespace SwipeClean.Core
{
    public sealed class ApplicationLifecycleBridge : MonoBehaviour
    {
        private void OnLowMemory()
        {
            Debug.LogWarning("[SwipeClean] Platform reported low memory.");
        }
    }
}

