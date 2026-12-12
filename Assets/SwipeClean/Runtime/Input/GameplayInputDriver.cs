using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.LowLevel;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace SwipeClean.Input
{
    /// <summary>Input System adapter. Callbacks only enqueue immutable raw samples.</summary>
    public sealed class GameplayInputDriver : MonoBehaviour
    {
        private const int DesktopPointerId = 0;
        private InputAction _pointAction;
        private InputAction _contactAction;
        private bool _desktopContactActive;
        private Finger _activeFinger;
        private int _activeTouchId;
        private Vector2 _lastTouchPosition;

        public event Action<RawPointerSample> SampleReceived;

        private void Awake()
        {
            _pointAction = new InputAction("Point", InputActionType.PassThrough, "<Mouse>/position");
            _pointAction.AddBinding("<Pen>/position");
            _contactAction = new InputAction("PrimaryContact", InputActionType.Button, "<Mouse>/press");
            _contactAction.AddBinding("<Pen>/press");
            _pointAction.performed += OnPoint;
            _contactAction.performed += OnContactPerformed;
            _contactAction.canceled += OnContactCancelled;
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            Touch.onFingerDown += OnFingerDown;
            Touch.onFingerMove += OnFingerMove;
            Touch.onFingerUp += OnFingerUp;
            _pointAction?.Enable();
            _contactAction?.Enable();
        }

        private void OnDisable()
        {
            Touch.onFingerDown -= OnFingerDown;
            Touch.onFingerMove -= OnFingerMove;
            Touch.onFingerUp -= OnFingerUp;
            EnhancedTouchSupport.Disable();

            if (_activeFinger != null)
            {
                _activeFinger = null;
                Emit(_activeTouchId, _lastTouchPosition, PointerPhase.Cancelled, InputState.currentTime);
            }
            if (_desktopContactActive)
            {
                _desktopContactActive = false;
                EmitDesktop(PointerPhase.Cancelled, InputState.currentTime);
            }

            _pointAction?.Disable();
            _contactAction?.Disable();
        }

        private void OnDestroy()
        {
            if (_pointAction != null)
            {
                _pointAction.performed -= OnPoint;
                _pointAction.Dispose();
            }

            if (_contactAction != null)
            {
                _contactAction.performed -= OnContactPerformed;
                _contactAction.canceled -= OnContactCancelled;
                _contactAction.Dispose();
            }
        }

        private void OnFingerDown(Finger finger)
        {
            if (_activeFinger != null || _desktopContactActive)
            {
                return;
            }

            var touch = finger.currentTouch;
            _activeFinger = finger;
            _activeTouchId = touch.touchId;
            _lastTouchPosition = touch.screenPosition;
            Emit(_activeTouchId, _lastTouchPosition, PointerPhase.Began, touch.time);
        }

        private void OnFingerMove(Finger finger)
        {
            if (finger != _activeFinger)
            {
                return;
            }

            var touch = finger.currentTouch;
            _lastTouchPosition = touch.screenPosition;
            Emit(_activeTouchId, _lastTouchPosition, PointerPhase.Moved, touch.time);
        }

        private void OnFingerUp(Finger finger)
        {
            if (finger != _activeFinger)
            {
                return;
            }

            var touch = finger.currentTouch;
            _activeFinger = null;
            var phase = touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled
                ? PointerPhase.Cancelled
                : PointerPhase.Ended;
            Emit(_activeTouchId, touch.screenPosition, phase, touch.time);
        }

        private void OnPoint(InputAction.CallbackContext context)
        {
            if (_desktopContactActive)
            {
                EmitDesktop(PointerPhase.Moved, context.time);
            }
        }

        private void OnContactPerformed(InputAction.CallbackContext context)
        {
            if (_desktopContactActive || _activeFinger != null)
            {
                return;
            }

            _desktopContactActive = true;
            EmitDesktop(PointerPhase.Began, context.time);
        }

        private void OnContactCancelled(InputAction.CallbackContext context)
        {
            if (!_desktopContactActive)
            {
                return;
            }

            _desktopContactActive = false;
            EmitDesktop(PointerPhase.Ended, context.time);
        }

        private void EmitDesktop(PointerPhase phase, double timeSeconds)
        {
            var position = _pointAction?.ReadValue<Vector2>() ?? Vector2.zero;
            Emit(DesktopPointerId, position, phase, timeSeconds);
        }

        private void Emit(int pointerId, Vector2 position, PointerPhase phase, double timeSeconds) =>
            SampleReceived?.Invoke(new RawPointerSample(pointerId, position, timeSeconds, phase));
    }
}
