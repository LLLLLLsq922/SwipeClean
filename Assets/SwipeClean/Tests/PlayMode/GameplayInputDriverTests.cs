using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SwipeClean.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SwipeClean.Tests.PlayMode
{
    public sealed class GameplayInputDriverTests : InputTestFixture
    {
        private GameObject _driverObject;
        private GameplayInputDriver _driver;
        private Touchscreen _touchscreen;
        private readonly List<RawPointerSample> _samples = new List<RawPointerSample>();

        public override void Setup()
        {
            base.Setup();
            _samples.Clear();
            _touchscreen = InputSystem.AddDevice<Touchscreen>();
            _driverObject = new GameObject("GameplayInputDriver Test");
            _driver = _driverObject.AddComponent<GameplayInputDriver>();
            _driver.SampleReceived += _samples.Add;
        }

        public override void TearDown()
        {
            if (_driver != null)
            {
                _driver.SampleReceived -= _samples.Add;
            }

            if (_driverObject != null)
            {
                Object.DestroyImmediate(_driverObject);
            }

            base.TearDown();
        }

        [Test]
        public void TouchPressMoveRelease_EmitsCompleteStrokeLifecycle()
        {
            BeginTouch(7, new Vector2(120f, 240f), screen: _touchscreen);
            MoveTouch(7, new Vector2(260f, 420f), screen: _touchscreen);
            EndTouch(7, new Vector2(260f, 420f), screen: _touchscreen);

            Assert.That(_samples, Is.Not.Empty);
            Assert.That(_samples[0].Phase, Is.EqualTo(PointerPhase.Began));
            Assert.That(_samples.Any(sample => sample.Phase == PointerPhase.Moved), Is.True);
            Assert.That(_samples[^1].Phase, Is.EqualTo(PointerPhase.Ended));
            Assert.That(_samples[^1].ScreenPositionPx, Is.EqualTo(new Vector2(260f, 420f)));
        }

        [Test]
        public void OwnerRelease_EndsStrokeWhileAnotherFingerIsStillDown()
        {
            var primary = new Vector2(120f, 240f);
            var secondary = new Vector2(500f, 700f);
            BeginTouch(7, primary, screen: _touchscreen);
            BeginTouch(8, secondary, screen: _touchscreen);
            MoveTouch(7, primary + Vector2.right, screen: _touchscreen);
            EndTouch(7, primary + Vector2.right, screen: _touchscreen);

            Assert.That(_samples.Select(sample => sample.Phase),
                Is.EqualTo(new[] { PointerPhase.Began, PointerPhase.Moved, PointerPhase.Ended }));
            Assert.That(_samples.Select(sample => sample.PointerId), Is.All.EqualTo(7));

            MoveTouch(8, secondary + Vector2.up, screen: _touchscreen);
            EndTouch(8, secondary + Vector2.up, screen: _touchscreen);
            Assert.That(_samples, Has.Count.EqualTo(3));

            BeginTouch(9, secondary, screen: _touchscreen);
            Assert.That(_samples[^1].Phase, Is.EqualTo(PointerPhase.Began));
            Assert.That(_samples[^1].PointerId, Is.EqualTo(9));
        }

        [Test]
        public void DisablingDriver_CancelsOnlyTheOwnedFinger()
        {
            var position = new Vector2(120f, 240f);
            BeginTouch(7, position, screen: _touchscreen);
            BeginTouch(8, position + Vector2.right, screen: _touchscreen);
            _driver.enabled = false;
            Assert.That(_samples.Select(sample => sample.Phase),
                Is.EqualTo(new[] { PointerPhase.Began, PointerPhase.Cancelled }));
            Assert.That(_samples[^1].PointerId, Is.EqualTo(7));

            _driver.enabled = true;
            MoveTouch(8, position + Vector2.up, screen: _touchscreen);
            EndTouch(8, position + Vector2.up, screen: _touchscreen);
            EndTouch(7, position, screen: _touchscreen);
            Assert.That(_samples, Has.Count.EqualTo(2));
        }
    }
}
