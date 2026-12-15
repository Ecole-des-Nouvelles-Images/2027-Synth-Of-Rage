using System;
using SynthOfRage.Scripts.Gameplay.Unit.Movement.Boundaries;
using SynthOfRage.Scripts.Gameplay.Unit.Movement.Transitions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Debug.MovementSpace
{
    /// <summary>
    /// Scene visualization only. It contains no gameplay state or update loop.
    /// </summary>
    [Serializable]
    public sealed class MovementSpaceDebugger
    {
        [FormerlySerializedAs("showVisualBox")]
        [Header("Visual Box")]
        [SerializeField] private bool _showVisualBox = true;
        [FormerlySerializedAs("visualBoxSize")] [SerializeField] private Vector3 _visualBoxSize = new Vector3(10f, 2f, 7f);
        [FormerlySerializedAs("visualBoxOffset")] [SerializeField] private Vector3 _visualBoxOffset = new Vector3(0f, 1f, 0f);
        [FormerlySerializedAs("showBoxWire")] [SerializeField] private bool _showBoxWire = true;
        [FormerlySerializedAs("showBoxSolid")] [SerializeField] private bool _showBoxSolid;

        [FormerlySerializedAs("limitColor")]
        [Header("Visual Colors")]
        [SerializeField] private Color _limitColor = Color.red;
        [FormerlySerializedAs("passableColor")] [SerializeField] private Color _passableColor = Color.green;
        [FormerlySerializedAs("boxColor")] [SerializeField] private Color _boxColor = new Color(1f, 1f, 1f, 0.15f);

        [FormerlySerializedAs("showLabels")]
        [Header("Visual")]
        [SerializeField] private bool _showLabels = true;

        [FormerlySerializedAs("showBlendDebug")]
        [Header("Blend Debug")]
        [SerializeField] private bool _showBlendDebug = true;
        [FormerlySerializedAs("blendDebugColor")] [SerializeField] private Color _blendDebugColor = Color.yellow;
        [FormerlySerializedAs("blendDebugPointRadius")] [SerializeField, Min(0.001f)] private float _blendDebugPointRadius = 0.08f;

        public void Draw(Gameplay.Unit.Movement.MovementSpace owner, bool includeBlendDebug = true)
        {
            if (owner == null)
                return;

            if (_showVisualBox)
                DrawVisualBox(owner);

            if (includeBlendDebug && _showBlendDebug)
                DrawAllBlendDebug(owner);
        }

        private void DrawVisualBox(Gameplay.Unit.Movement.MovementSpace owner)
        {
            Matrix4x4 previousMatrix = Gizmos.matrix;
            Gizmos.matrix = owner.transform.localToWorldMatrix;

            if (_showBoxSolid)
            {
                Gizmos.color = _boxColor;
                Gizmos.DrawCube(owner.CenterPos + _visualBoxOffset, _visualBoxSize);
            }

            if (_showBoxWire)
            {
                Gizmos.color = _boxColor;
                Gizmos.DrawWireCube(owner.CenterPos + _visualBoxOffset, _visualBoxSize);
            }

            Gizmos.matrix = previousMatrix;
            DrawLimits(owner);
        }

        private void DrawLimits(Gameplay.Unit.Movement.MovementSpace owner)
        {
            MSBoundary boundaries = owner.Boundaries;
            if (boundaries == null)
                return;

            DrawSide(owner, boundaries.LeftSide, Gameplay.Unit.Movement.MovementSpace.Boundary.SideLeft);
            DrawSide(owner, boundaries.RightSide, Gameplay.Unit.Movement.MovementSpace.Boundary.SideRight);
            DrawSide(owner, boundaries.FrontSide, Gameplay.Unit.Movement.MovementSpace.Boundary.DepthMin);
            DrawSide(owner, boundaries.BackSide, Gameplay.Unit.Movement.MovementSpace.Boundary.DepthMax);
        }

        private void DrawSide(
            Gameplay.Unit.Movement.MovementSpace owner,
            MSBoundary.BoundarySide side,
            Gameplay.Unit.Movement.MovementSpace.Boundary boundary)
        {
            Vector3 center = owner.CenterPos + side.Position;
            bool isDepth = boundary == Gameplay.Unit.Movement.MovementSpace.Boundary.DepthMin ||
                           boundary == Gameplay.Unit.Movement.MovementSpace.Boundary.DepthMax;

            float halfHorizontal = isDepth
                ? _visualBoxSize.x * 0.5f
                : _visualBoxSize.z * 0.5f;

            float halfVertical = _visualBoxSize.y * 0.5f;
            Vector3 horizontalAxis = isDepth ? owner.transform.right : owner.transform.forward;
            Vector3 verticalAxis = owner.transform.up;
            Vector3 worldCenter = owner.transform.TransformPoint(center);

            Vector3 bottomLeft = worldCenter - horizontalAxis * halfHorizontal - verticalAxis * halfVertical;
            Vector3 bottomRight = worldCenter + horizontalAxis * halfHorizontal - verticalAxis * halfVertical;
            Vector3 topLeft = worldCenter - horizontalAxis * halfHorizontal + verticalAxis * halfVertical;
            Vector3 topRight = worldCenter + horizontalAxis * halfHorizontal + verticalAxis * halfVertical;

            Gizmos.color = side.IsLimit ? _limitColor : _passableColor;
            Gizmos.DrawLine(bottomLeft, bottomRight);
            Gizmos.DrawLine(bottomRight, topRight);
            Gizmos.DrawLine(topRight, topLeft);
            Gizmos.DrawLine(topLeft, bottomLeft);

#if UNITY_EDITOR
            if (_showLabels)
            {
                string label = boundary + (side.IsLimit ? " [LIMIT]" : " [PASSABLE]");
                Handles.Label(worldCenter, label);
            }
#endif
        }

        /// <summary>
        /// Draws the exact orthogonal corridor used by transition discovery,
        /// including the depth rails and both cross-sections at the outside elbow.
        /// Editor visualization only; it does not participate in runtime movement.
        /// </summary>
        public void DrawBlendConnection(Gameplay.Unit.Movement.MovementSpace owner, Gameplay.Unit.Movement.MovementSpace.Boundary boundary)
        {
#if UNITY_EDITOR
            if (owner == null || !_showBlendDebug)
                return;

            MovementSpaceConnection connection = owner.GetConnection(boundary);
            if (connection == null || !connection.BlendEnabled ||
                connection.Target == null || connection.Target == owner)
                return;

            Gameplay.Unit.Movement.MovementSpace target = connection.Target;
            if (!owner.TryGetBlendCorridorPath(boundary, out Vector3[] points) ||
                points == null || points.Length != 3)
                return;

            Vector3 start = points[0];
            Vector3 corner = points[1];
            Vector3 end = points[2];

            Gizmos.color = _blendDebugColor;
            Gizmos.DrawLine(start, corner);
            Gizmos.DrawLine(corner, end);
            Gizmos.DrawSphere(start, _blendDebugPointRadius);
            Gizmos.DrawSphere(corner, _blendDebugPointRadius * 1.5f);
            Gizmos.DrawSphere(end, _blendDebugPointRadius);

            DrawDepthRails(owner, boundary, start, corner);
            DrawDepthRails(target, connection.TargetEntryBoundary, corner, end);

            Handles.Label(start, $"{owner.name} / {boundary} : START");
            Handles.Label(corner, $"OUTSIDE CORNER\n{owner.name} -> {target.name}");
            Handles.Label(end, $"{target.name} / {connection.TargetEntryBoundary} : END");
#endif
        }

#if UNITY_EDITOR
        private void DrawDepthRails(
            Gameplay.Unit.Movement.MovementSpace owner,
            Gameplay.Unit.Movement.MovementSpace.Boundary entryBoundary,
            Vector3 pathStart,
            Vector3 pathEnd)
        {
            bool sideEntry =
                entryBoundary == Gameplay.Unit.Movement.MovementSpace.Boundary.SideLeft ||
                entryBoundary == Gameplay.Unit.Movement.MovementSpace.Boundary.SideRight;

            MSBoundary.BoundarySide minSide = sideEntry
                ? owner.Boundaries.FrontSide
                : owner.Boundaries.LeftSide;
            MSBoundary.BoundarySide maxSide = sideEntry
                ? owner.Boundaries.BackSide
                : owner.Boundaries.RightSide;

            Vector3 localAxis = sideEntry ? Vector3.forward : Vector3.right;
            Vector3 worldAxis = owner.transform.TransformDirection(localAxis).normalized;
            float minValue = sideEntry ? minSide.Position.z : minSide.Position.x;
            float maxValue = sideEntry ? maxSide.Position.z : maxSide.Position.x;

            Vector3 minPlane = owner.transform.TransformPoint(owner.CenterPos + localAxis * minValue);
            Vector3 maxPlane = owner.transform.TransformPoint(owner.CenterPos + localAxis * maxValue);

            Vector3 minOffset = worldAxis * Vector3.Dot(minPlane - pathStart, worldAxis);
            Vector3 maxOffset = worldAxis * Vector3.Dot(maxPlane - pathStart, worldAxis);

            Vector3 startMin = pathStart + minOffset;
            Vector3 endMin = pathEnd + minOffset;
            Vector3 startMax = pathStart + maxOffset;
            Vector3 endMax = pathEnd + maxOffset;

            Gizmos.color = minSide.IsLimit ? _limitColor : _passableColor;
            Gizmos.DrawLine(startMin, endMin);
            Gizmos.DrawSphere(startMin, _blendDebugPointRadius * 0.75f);
            Gizmos.DrawSphere(endMin, _blendDebugPointRadius * 0.75f);

            Gizmos.color = maxSide.IsLimit ? _limitColor : _passableColor;
            Gizmos.DrawLine(startMax, endMax);
            Gizmos.DrawSphere(startMax, _blendDebugPointRadius * 0.75f);
            Gizmos.DrawSphere(endMax, _blendDebugPointRadius * 0.75f);

            // Cross-sections make the exact allowed depth interval visible at
            // both ends of this leg, especially where the two legs meet.
            Gizmos.color = _blendDebugColor;
            Gizmos.DrawLine(startMin, startMax);
            Gizmos.DrawLine(endMin, endMax);
        }
#endif

        private void DrawAllBlendDebug(Gameplay.Unit.Movement.MovementSpace owner)
        {
            DrawBlendDebug(owner, Gameplay.Unit.Movement.MovementSpace.Boundary.DepthMin);
            DrawBlendDebug(owner, Gameplay.Unit.Movement.MovementSpace.Boundary.DepthMax);
            DrawBlendDebug(owner, Gameplay.Unit.Movement.MovementSpace.Boundary.SideLeft);
            DrawBlendDebug(owner, Gameplay.Unit.Movement.MovementSpace.Boundary.SideRight);
        }

        private void DrawBlendDebug(Gameplay.Unit.Movement.MovementSpace owner, Gameplay.Unit.Movement.MovementSpace.Boundary boundary)
        {
            DrawBlendConnection(owner, boundary);
        }
    }
}