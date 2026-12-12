using System.Collections;
using NUnit.Framework;
using SwipeClean.Cleaning;
using SwipeClean.Levels;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace SwipeClean.Tests.PlayMode
{
    public sealed class FingerprintCleaningTests
    {
        [UnityTest]
        public IEnumerator Fingerprint_WipeChangesOnlyTouchedGlassAndFinishesOnceClean()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Assert.Ignore("This test needs a graphics device to render the fingerprint.");
            }

            var root = new GameObject("Fingerprint cleaning test");
            var surface = root.AddComponent<GpuCleaningSurface>();
            using var session = new LevelSession("level_01", () => Time.realtimeSinceStartupAsDouble);
            try
            {
                Assert.That(surface.Initialize(), Is.True);
                session.Start();
                surface.CoverageSampled += value => session.RecordCleanliness(value);
                yield return WaitFor(() => surface.IsCoverageReady, "initial coverage");

                var dirty = ReadSurface(surface.OutputTexture);
                // Use the production stroke dose so missing or imperceptible feedback is caught.
                var cloth = ClothWipeProfile.TutorialOil.Resolve(0f, 0f);
                Assert.That(surface.Enqueue(new BrushCommand(0, BrushOperation.Clean, new Vector2(0.5f, 0.5f),
                    Vector2.right, cloth.RadiusUv, 0.72f, cloth.StrengthPerSecond, 0f, 0f, 1f / 60f, 1)), Is.True);
                yield return WaitFor(() => surface.PendingCommandCount == 0, "first wipe");

                var wiped = ReadSurface(surface.OutputTexture);
                var width = surface.OutputTexture.width;
                var center = (width / 2) * width + width / 2;
                Assert.That(ColorDifference(dirty[center], wiped[center]), Is.GreaterThan(4));
                Assert.That(wiped[width / 4 * width + width / 2], Is.EqualTo(dirty[width / 4 * width + width / 2]));
                yield return WaitFor(() => surface.Cleanliness01 > 0f, "partial cleaning coverage");
                Assert.That(session.State, Is.EqualTo(LevelSessionState.Running));

                uint sequence = 2;
                for (var y = 1; y <= 3; y++)
                {
                    for (var x = 1; x <= 3; x++)
                    {
                        var stamp = new BrushCommand(0, BrushOperation.Clean, new Vector2(x, y) * 0.25f,
                            Vector2.right, 0.36f, 1f, 30f, 0f, 0f, 1f / 15f, sequence++);
                        Assert.That(surface.Enqueue(stamp), Is.True);
                    }
                }

                yield return WaitFor(() => session.State == LevelSessionState.Completed, "two clean coverage samples");
                Assert.That(surface.Cleanliness01, Is.EqualTo(1f).Within(0.001f));
                var clean = ReadSurface(surface.OutputTexture);
                Assert.That(ColorDifference(dirty[center], clean[center]), Is.GreaterThan(18));

                Assert.That(surface.Initialize(), Is.True);
                var restarted = ReadSurface(surface.OutputTexture);
                Assert.That(restarted[center], Is.EqualTo(dirty[center]));
                Assert.That(surface.Cleanliness01, Is.Zero);
            }
            finally
            {
                surface.Dispose();
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator Dust_PushMovesInteriorMassAndClearsItAtTheEdge()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Assert.Ignore("This test needs a graphics device to move the dust.");
            }

            var root = new GameObject("Dust cleaning test");
            var surface = root.AddComponent<GpuCleaningSurface>();
            try
            {
                Assert.That(surface.Initialize(128), Is.True);
                Assert.That(surface.Enqueue(Air(Vector2.one * 0.5f, 1)), Is.False);
                Assert.That(surface.Initialize(128, SurfaceStain.Dust), Is.True);
                yield return WaitFor(() => surface.IsCoverageReady, "initial dust coverage");
                var before = ReadSurface(surface.OutputTexture);
                var samples = 0;
                surface.CoverageSampled += _ => samples++;

                Assert.That(surface.Enqueue(Air(Vector2.one * 0.5f, 2), Time.realtimeSinceStartupAsDouble), Is.True);
                yield return WaitFor(() => samples >= 2 && surface.PendingCommandCount == 0, "interior dust transfer");
                var after = ReadSurface(surface.OutputTexture);
                Assert.That(surface.Cleanliness01, Is.LessThan(0.004f));
                Assert.That(surface.LastInputToSubmitMilliseconds, Is.GreaterThanOrEqualTo(0d));
                Assert.That(surface.LastReadbackMilliseconds, Is.GreaterThanOrEqualTo(0d));
                Assert.That(surface.PeakQueueDepth, Is.EqualTo(1));
                var changed = 0;
                for (var i = 0; i < after.Length; i++)
                {
                    if (ColorDifference(before[i], after[i]) > 6)
                        changed++;
                }
                Assert.That(changed, Is.GreaterThan(30));
                Assert.That(after[5 * 128 + 5], Is.EqualTo(before[5 * 128 + 5]));

                uint sequence = 3;
                for (var y = 0; y < 5; y++)
                {
                    for (var x = 0; x < 12; x++)
                    {
                        for (var pulse = 0; pulse < 4; pulse++)
                        {
                            Assert.That(surface.Enqueue(Air(new Vector2(0.10f + x * 0.08f, 0.12f + y * 0.19f),
                                sequence++)), Is.True);
                        }
                    }
                }
                yield return WaitFor(() => surface.PendingCommandCount == 0, "air-only sweep");
                yield return WaitFor(() => surface.Cleanliness01 >= 0.92f, "edge removal to the dust completion threshold");
                Assert.That(surface.DroppedCommandCount, Is.Zero);
            }
            finally
            {
                surface.Dispose();
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator Dust_HasLocalGrainContrastBeforeCleaning()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Assert.Ignore("This test needs a graphics device to render the dust.");
            }

            var root = new GameObject("Dust grain contrast test");
            var surface = root.AddComponent<GpuCleaningSurface>();
            try
            {
                const int resolution = 512;
                Assert.That(surface.Initialize(resolution, SurfaceStain.Dust), Is.True);
                yield return WaitFor(() => surface.IsCoverageReady, "initial dust coverage");
                var pixels = ReadSurface(surface.OutputTexture);
                var compared = 0;
                var contrast = 0f;
                for (var y = 160; y < 352; y += 3)
                {
                    for (var x = 160; x < 352; x += 3)
                    {
                        var pixel = y * resolution + x;
                        contrast += ColorDifference(pixels[pixel], pixels[pixel + 2]);
                        compared++;
                    }
                }
                Assert.That(contrast / compared, Is.GreaterThan(5f), "Thin dust lost its fine grain.");
            }
            finally
            {
                surface.Dispose();
                Object.Destroy(root);
            }
        }

        private static BrushCommand Air(Vector2 center, uint sequence) => new BrushCommand(0, BrushOperation.Push,
            center, Vector2.right, 0.27f, 0.54f, 20f, 0f, 0f, 0.045f, sequence);

        private static IEnumerator WaitFor(System.Func<bool> condition, string step)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 8d;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return null;
            }

            Assert.That(condition(), Is.True, $"Timed out waiting for {step}.");
        }

        private static Color32[] ReadSurface(RenderTexture surface)
        {
            var previous = RenderTexture.active;
            var image = new Texture2D(surface.width, surface.height, TextureFormat.RGBA32, false, true);
            try
            {
                RenderTexture.active = surface;
                image.ReadPixels(new Rect(0, 0, surface.width, surface.height), 0, 0);
                return image.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(image);
            }
        }

        private static int ColorDifference(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
    }
}
