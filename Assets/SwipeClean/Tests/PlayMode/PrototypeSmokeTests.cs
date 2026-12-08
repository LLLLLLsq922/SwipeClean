using System.Collections;
using NUnit.Framework;
using SwipeClean.Cleaning;
using SwipeClean.Core;
using SwipeClean.Input;
using SwipeClean.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SwipeClean.Tests.PlayMode
{
    public sealed class PrototypeSmokeTests
    {
        [UnityTest]
        public IEnumerator RuntimeBootstrap_CreatesServicesAndPrototypeUi()
        {
            if (GameBootstrap.Current == null)
            {
                new GameObject("Test AppRoot").AddComponent<GameBootstrap>();
            }

            if (Object.FindFirstObjectByType<PrototypeFlowController>() == null)
            {
                new GameObject("Test Prototype UI").AddComponent<PrototypeFlowController>();
            }

            yield return null;

            Assert.That(GameBootstrap.Current, Is.Not.Null);
            Assert.That(Object.FindFirstObjectByType<PrototypeFlowController>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator FirstLevel_ClothContactAndAudioStopOnPauseAndResumeOnNextStroke()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.Ignore("This test needs a graphics device for the first level.");
            }

            var controller = Object.FindFirstObjectByType<PrototypeFlowController>();
            Assert.That(controller, Is.Not.Null);
            GameObject.Find("开始清洁").GetComponent<Button>().onClick.Invoke();
            try
            {
                var surface = controller.GetComponent<GpuCleaningSurface>();
                Assert.That(surface, Is.Not.Null);
                var deadline = Time.realtimeSinceStartupAsDouble + 8d;
                while (!surface.IsCoverageReady && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    yield return null;
                }

                Assert.That(surface.IsCoverageReady, Is.True);
                var glass = GameObject.Find("CleaningSurface").GetComponent<RectTransform>();
                var contact = glass.Find("ClothContact").GetComponent<Graphic>();
                var audio = controller.GetComponentInChildren<AudioSource>();
                Assert.That(audio.clip, Is.Not.Null);
                Assert.That(audio.loop, Is.True);
                Assert.That(contact.enabled, Is.False);

                var center = RectTransformUtility.WorldToScreenPoint(null, glass.TransformPoint(glass.rect.center));
                controller.SendMessage("OnRawPointerSample", new RawPointerSample(0, center, 1d, PointerPhase.Began));
                Assert.That(contact.enabled, Is.True);
                Assert.That(surface.PendingCommandCount, Is.GreaterThan(0));
                controller.SendMessage("OnRawPointerSample",
                    new RawPointerSample(0, center + Vector2.right * 20f, 1.03d, PointerPhase.Moved));
                Assert.That(surface.PendingCommandCount, Is.GreaterThan(1));

                GameObject.Find("暂停").GetComponent<Button>().onClick.Invoke();
                Assert.That(contact.enabled, Is.False);
                Assert.That(audio.isPlaying, Is.False);
                Assert.That(surface.enabled, Is.False);
                GameObject.Find("继续").GetComponent<Button>().onClick.Invoke();
                Assert.That(surface.enabled, Is.True);

                controller.SendMessage("OnRawPointerSample", new RawPointerSample(0, center, 2d, PointerPhase.Began));
                Assert.That(contact.enabled, Is.True);
                controller.SendMessage("OnRawPointerSample", new RawPointerSample(0, center, 2.05d, PointerPhase.Ended));
                Assert.That(contact.enabled, Is.False);
            }
            finally
            {
                controller.SendMessage("ExitLevel");
            }
        }

        [UnityTest]
        public IEnumerator FirstLevel_CompletionRunsOnceAndResultsKeepBothSnapshots()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.Ignore("This test needs a graphics device for the first level.");
            }

            var controller = Object.FindFirstObjectByType<PrototypeFlowController>();
            GameObject.Find("开始清洁").GetComponent<Button>().onClick.Invoke();
            try
            {
                controller.SendMessage("OnApplicationFocus", true);
                var surface = controller.GetComponent<GpuCleaningSurface>();
                yield return WaitFor(() => surface.IsCoverageReady);
                for (var y = 1; y <= 3; y++)
                {
                    for (var x = 1; x <= 3; x++)
                    {
                        var stamp = new BrushCommand(0, BrushOperation.Clean, new Vector2(x, y) * 0.25f,
                            Vector2.right, 0.36f, 1f, 30f, 0f, 0f, 1f / 15f, (uint)(y * 3 + x));
                        Assert.That(surface.Enqueue(stamp), Is.True);
                    }
                }

                yield return WaitFor(() => GameObject.Find("CompletionPolish") != null);
                Assert.That(surface.enabled, Is.False);
                Assert.That(GameObject.Find("暂停").GetComponent<Button>().interactable, Is.False);
                controller.SendMessage("OnCoverageSampled", 1f);
                Assert.That(GameObject.Find("CleaningSurface").transform.childCount, Is.EqualTo(2));

                yield return WaitFor(() => GameObject.Find("Results") != null);
                var before = GameObject.Find("擦拭前").GetComponentInChildren<RawImage>().texture as RenderTexture;
                var after = GameObject.Find("擦拭后").GetComponentInChildren<RawImage>().texture as RenderTexture;
                Assert.That(before, Is.Not.Null);
                Assert.That(after, Is.Not.Null);
                Assert.That(before.IsCreated() && after.IsCreated(), Is.True);
                Assert.That(before, Is.Not.SameAs(after));

                GameObject.Find("再擦一次").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(before == null && after == null, Is.True);
                Assert.That(GameObject.Find("CompletionPolish"), Is.Null);
            }
            finally
            {
                if (GameObject.Find("Results") != null)
                {
                    controller.SendMessage("ReturnHomeFromResults");
                }
                else
                {
                    controller.SendMessage("ExitLevel");
                }
            }
        }

        private static IEnumerator WaitFor(System.Func<bool> ready)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 8d;
            while (!ready() && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return null;
            }
            Assert.That(ready(), Is.True);
        }
    }
}

