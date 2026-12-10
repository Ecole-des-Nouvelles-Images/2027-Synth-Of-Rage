#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION // Player settings > Managed Code Variant > "Instrumented" or below

using UnityEngine;
using UnityEngine.UIElements;

namespace SynthOfRage.Scripts.Debug.UI
{
    /// <summary>
    /// A <see cref="PointerManipulator"/> attached to a panel's header that makes the whole panel draggable
    /// with the left mouse button.<br/>
    /// A <i>manipulator</i> is UTK's way to attach input behavior to an element: it registers callbacks
    /// (<c>PointerDown/Move/Up</c>) on its <see cref="PointerManipulator.target"/> (the header) and moves the parent panel by writing
    /// its inline <c>style.left/top</c>, which overrides the default USS position.
    /// </summary>
    public sealed class PanelDragManipulator : PointerManipulator
    {
        private readonly VisualElement _panel;

        private Vector2 _pointerStart;
        private Vector2 _panelStart;
        private bool _dragging;

        public PanelDragManipulator(VisualElement panel)
        {
            _panel = panel;
        }

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(OnPointerDown);
            target.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            target.RegisterCallback<PointerUpEvent>(OnPointerUp);
            target.RegisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(OnPointerDown);
            target.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
            target.UnregisterCallback<PointerUpEvent>(OnPointerUp);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || _dragging) return;

            _dragging = true;
            _pointerStart = evt.position;
            _panelStart = new Vector2(_panel.layout.x, _panel.layout.y);
            target.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (!_dragging || !target.HasPointerCapture(evt.pointerId)) return;

            Vector2 delta = (Vector2)evt.position - _pointerStart;
            _panel.style.left = _panelStart.x + delta.x;
            _panel.style.top = _panelStart.y + delta.y;
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (!_dragging) return;

            _dragging = false;
            if (target.HasPointerCapture(evt.pointerId))
                target.ReleasePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnPointerCaptureOut(PointerCaptureOutEvent evt)
        {
            _dragging = false;
        }
    }
}

#endif
