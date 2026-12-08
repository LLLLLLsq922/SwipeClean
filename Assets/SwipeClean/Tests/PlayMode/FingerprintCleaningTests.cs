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
