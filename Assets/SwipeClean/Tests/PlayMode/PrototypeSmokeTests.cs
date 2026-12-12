using System.Collections;
using NUnit.Framework;
using SwipeClean.Application;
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
                Assert.That(surface.PendingCommandCount, Is.Zero);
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
        public IEnumerator FirstLevel_BackgroundAndFocusLossRequireExplicitResume()
        {
            var controller = Object.FindFirstObjectByType<PrototypeFlowController>();
            GameObject.Find("开始清洁").GetComponent<Button>().onClick.Invoke();
            try
            {
                var surface = controller.GetComponent<GpuCleaningSurface>();
                var driver = controller.GetComponent<GameplayInputDriver>();
                yield return WaitFor(() => surface.IsCoverageReady);
                controller.SendMessage("OnApplicationFocus", false);
                var overlay = GameObject.Find("PauseOverlay");
                Assert.That(overlay, Is.Not.Null);
                controller.SendMessage("OnApplicationPause", true);
                Assert.That(GameObject.Find("PauseOverlay"), Is.SameAs(overlay));
                Assert.That(GameBootstrap.Current.StateMachine.Current, Is.EqualTo(AppState.Paused));
                Assert.That(surface.enabled || driver.enabled, Is.False);

                controller.SendMessage("OnApplicationFocus", true);
                GameObject.Find("继续").GetComponent<Button>().onClick.Invoke();
                Assert.That(GameBootstrap.Current.StateMachine.Current, Is.EqualTo(AppState.Paused));
                controller.SendMessage("OnApplicationPause", false);
                Assert.That(GameObject.Find("PauseOverlay"), Is.SameAs(overlay));
                Assert.That(Time.timeScale, Is.Zero);

                GameObject.Find("继续").GetComponent<Button>().onClick.Invoke();
                Assert.That(GameBootstrap.Current.StateMachine.Current, Is.EqualTo(AppState.Playing));
                Assert.That(surface.enabled && driver.enabled, Is.True);
                Assert.That(GameObject.Find("PauseOverlay"), Is.Null);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
            }
            finally
            {
                controller.SendMessage("OnApplicationPause", false);
                controller.SendMessage("OnApplicationFocus", true);
                controller.SendMessage("ExitLevel");
            }
        }

        [UnityTest]
        public IEnumerator SecondLevel_AirToolActivationAndResidualHintFollowTheGameplayFlow()
        {
            var controller = Object.FindFirstObjectByType<PrototypeFlowController>();
            GameObject.Find("开始清洁").GetComponent<Button>().onClick.Invoke();
            try
            {
                controller.SendMessage("OnCoverageSampled", 0.90f);
                controller.SendMessage("OnCoverageSampled", 0.90f);
                yield return WaitFor(() => GameObject.Find("Results") != null);
                GameObject.Find("下一关").GetComponent<Button>().onClick.Invoke();
                yield return null;
                var surface = controller.GetComponent<GpuCleaningSurface>();
                yield return WaitFor(() => surface.IsCoverageReady);

                var cloth = GameObject.Find("干布").GetComponent<Button>();
                var air = GameObject.Find("气吹").GetComponent<Button>();
                Assert.That(cloth.interactable, Is.False);
                Assert.That(air.interactable, Is.True);
                air.onClick.Invoke();
                Assert.That(air.interactable, Is.False);

                var glass = GameObject.Find("CleaningSurface").GetComponent<RectTransform>();
                var edge = RectTransformUtility.WorldToScreenPoint(null,
                    glass.TransformPoint(new Vector2(glass.rect.xMax - glass.rect.width * 0.04f, 0f)));
                controller.SendMessage("OnRawPointerSample", new RawPointerSample(0, edge, 1d, PointerPhase.Began));
                var contact = glass.Find("ClothContact").GetComponent<Graphic>();
                Assert.That(contact.enabled, Is.True);
                yield return WaitFor(() => surface.Cleanliness01 > 0.005f);
                cloth.onClick.Invoke();
                Assert.That(contact.enabled, Is.False);
                Assert.That(surface.PendingCommandCount, Is.Zero);

                controller.SendMessage("OnCoverageSampled", 0.87f);
                Assert.That(GameObject.Find("ResidualDustHint"), Is.Not.Null);
                controller.SendMessage("OnCoverageSampled", 0.92f);
                Assert.That(GameObject.Find("CompletionPolish"), Is.Null);
                controller.SendMessage("OnCoverageSampled", 0.92f);
                yield return WaitFor(() => GameObject.Find("Results") != null);
            }
            finally
            {
                if (GameObject.Find("Results") != null)
                    controller.SendMessage("ReturnHomeFromResults");
                else
                    controller.SendMessage("ExitLevel");
            }
        }

        [UnityTest]
        public IEnumerator FirstLevel_FixedWipeKeepsCleaningWithinFivePercentAcrossInputRates()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.Ignore("This test needs a graphics device for the first level.");
            }

            var controller = Object.FindFirstObjectByType<PrototypeFlowController>();
            var rates = new[] { 30, 60, 120 };
            foreach (var duration in new[] { 0.6d, 0.1d })
            {
                var minimum = 1f;
                var maximum = 0f;
                foreach (var rate in rates)
                {
                    GameObject.Find("开始清洁").GetComponent<Button>().onClick.Invoke();
                    try
                    {
                        yield return null;
                        var surface = controller.GetComponent<GpuCleaningSurface>();
                        yield return WaitFor(() => surface.IsCoverageReady);
                        var glass = GameObject.Find("CleaningSurface").GetComponent<RectTransform>();
                        var from = new Vector2(-0.36f * glass.rect.width, -0.04f * glass.rect.height);
                        var to = new Vector2(0.36f * glass.rect.width, 0.04f * glass.rect.height);
                        var stepCount = (int)System.Math.Round(rate * duration);
                        var finalSnapshot = -1f;
                        var finishedAt = double.PositiveInfinity;
                        surface.CoverageSampled += value =>
                        {
                            if (surface.LastCoverageRequestTimeSeconds >= finishedAt && surface.PendingCommandCount == 0)
                                finalSnapshot = value;
                        };

                        for (var step = 0; step <= stepCount; step++)
                        {
                            var phase = step == 0 ? PointerPhase.Began :
                                step == stepCount ? PointerPhase.Ended : PointerPhase.Moved;
                            var local = Vector2.Lerp(from, to, step / (float)stepCount);
                            var screen = RectTransformUtility.WorldToScreenPoint(null, glass.TransformPoint(local));
                            controller.SendMessage("OnRawPointerSample", new RawPointerSample(0, screen, 1d + step / (double)rate, phase));
                            if (phase == PointerPhase.Ended)
                                finishedAt = Time.realtimeSinceStartupAsDouble;
                            yield return null;
                        }

                        yield return WaitFor(() => finalSnapshot >= 0f);
                        Assert.That(finalSnapshot, Is.GreaterThan(0.02f));
                        Assert.That(surface.DroppedCommandCount, Is.Zero);
                        minimum = Mathf.Min(minimum, finalSnapshot);
                        maximum = Mathf.Max(maximum, finalSnapshot);
                        TestContext.Out.WriteLine($"Wipe {duration:0.0}s at {rate} Hz: {finalSnapshot:P3}");
                    }
                    finally
                    {
                        controller.SendMessage("ExitLevel");
                    }
                    yield return null;
                }
                Assert.That((maximum - minimum) / maximum, Is.LessThanOrEqualTo(0.05f),
                    $"Fixed {duration:0.0}s wipe varied from {minimum:P3} to {maximum:P3}.");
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
                var firstPassAt = -1d;
                var confirmingRequestAt = -1d;
                var passingCount = 0;
                surface.CoverageSampled += value =>
                {
                    if (value < 0.90f)
                        return;

                    passingCount++;
                    if (passingCount == 1)
                        firstPassAt = Time.realtimeSinceStartupAsDouble;
                    else if (passingCount == 2)
                        confirmingRequestAt = surface.LastCoverageRequestTimeSeconds;
                };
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
                Assert.That(passingCount, Is.EqualTo(2));
                Assert.That(confirmingRequestAt - firstPassAt, Is.InRange(0d, 0.10d));
                TestContext.Out.WriteLine($"Confirmation readback requested {(confirmingRequestAt - firstPassAt) * 1000d:0.0} ms after the first passing sample.");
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

