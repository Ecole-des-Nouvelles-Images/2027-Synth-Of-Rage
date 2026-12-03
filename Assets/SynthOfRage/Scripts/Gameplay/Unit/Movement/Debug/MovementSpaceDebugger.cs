using System;
using SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Boundaries;
using SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Transitions;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Debug
{
    /// <summary>
    /// Scene visualization only. It contains no gameplay state or update loop.
    /// </summary>
    [Serializable]
    public sealed class MovementSpaceDebugger
    {
        [Header("Visual Box")]
        [SerializeField] private bool showVisualBox = true;
        [SerializeField] private Vector3 visualBoxSize = new Vector3(10f, 2f, 7f);
        [SerializeField] private Vector3 visualBoxOffset = new Vector3(0f, 1f, 0f);
        [SerializeField] private bool showBoxWire = true;
        [SerializeField] private bool showBoxSolid;

        [Header("Visual Colors")]
        [SerializeField] private Color limitColor = Color.red;
        [SerializeField] private Color passableColor = Color.green;
        [SerializeField] private Color boxColor = new Color(1f, 1f, 1f, 0.15f);

        [Header("Visual")]
        [SerializeField] private bool showLabels = true;

        [Header("Blend Debug")]
        [SerializeField] private bool showBlendDebug = true;
        [SerializeField] private Color blendDebugColor = Color.yellow;
        [SerializeField, Min(0.001f)] private float blendDebugPointRadius = 0.08f;

        public void Draw(MovementSpace owner, bool includeBlendDebug = true)
        {
            if (owner == null)
                return;

            if (showVisualBox)
                DrawVisualBox(owner);

            if (includeBlendDebug && showBlendDebug)
                DrawAllBlendDebug(owner);
        }

        private void DrawVisualBox(MovementSpace owner)
        {
            Matrix4x4 previousMatrix = Gizmos.matrix;
            Gizmos.matrix = owner.transform.localToWorldMatrix;

            if (showBoxSolid)
            {
                Gizmos.color = boxColor;
                Gizmos.DrawCube(owner.CenterPos + visualBoxOffset, visualBoxSize);
            }

            if (showBoxWire)
            {
                Gizmos.color = boxColor;
                Gizmos.DrawWireCube(owner.CenterPos + visualBoxOffset, visualBoxSize);
            }

            Gizmos.matrix = previousMatrix;
            DrawLimits(owner);
        }

        private void DrawLimits(MovementSpace owner)
        {
            MSBoundary boundaries = owner.Boundaries;
            if (boundaries == null)
                return;

            DrawSide(owner, boundaries.LeftSide, MovementSpace.Boundary.SideLeft);
            DrawSide(owner, boundaries.RightSide, MovementSpace.Boundary.SideRight);
            DrawSide(owner, boundaries.FrontSide, MovementSpace.Boundary.DepthMin);
            DrawSide(owner, boundaries.BackSide, MovementSpace.Boundary.DepthMax);
        }

        private void DrawSide(
            MovementSpace owner,
            MSBoundary.BoundarySide side,
            MovementSpace.Boundary boundary)
        {
            Vector3 center = owner.CenterPos + side.Position;
            bool isDepth = boundary == MovementSpace.Boundary.DepthMin ||
                           boundary == MovementSpace.Boundary.DepthMax;

            float halfHorizontal = isDepth
                ? visualBoxSize.x * 0.5f
                : visualBoxSize.z * 0.5f;

            float halfVertical = visualBoxSize.y * 0.5f;
            Vector3 horizontalAxis = isDepth ? owner.transform.right : owner.transform.forward;
            Vector3 verticalAxis = owner.transform.up;
            Vector3 worldCenter = owner.transform.TransformPoint(center);

            Vector3 bottomLeft = worldCenter - horizontalAxis * halfHorizontal - verticalAxis * halfVertical;
            Vector3 bottomRight = worldCenter + horizontalAxis * halfHorizontal - verticalAxis * halfVertical;
            Vector3 topLeft = worldCenter - horizontalAxis * halfHorizontal + verticalAxis * halfVertical;
            Vector3 topRight = worldCenter + horizontalAxis * halfHorizontal + verticalAxis * halfVertical;

            Gizmos.color = side.IsLimit ? limitColor : passableColor;
            Gizmos.DrawLine(bottomLeft, bottomRight);
            Gizmos.DrawLine(bottomRight, topRight);
            Gizmos.DrawLine(topRight, topLeft);
            Gizmos.DrawLine(topLeft, bottomLeft);

#if UNITY_EDITOR
            if (showLabels)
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
        public void DrawBlendConnection(MovementSpace owner, MovementSpace.Boundary boundary)
        {
#if UNITY_EDITOR
            if (owner == null || !showBlendDebug)
                return;

            MovementSpaceConnection connection = owner.GetConnection(boundary);
            if (connection == null || !connection.BlendEnabled ||
                connection.Target == null || connection.Target == owner)
                return;

            MovementSpace target = connection.Target;
            if (!owner.TryGetBlendCorridorPath(boundary, out Vector3[] points) ||
                points == null || points.Length != 3)
                return;

            Vector3 start = points[0];
            Vector3 corner = points[1];
            Vector3 end = points[2];

            Gizmos.color = blendDebugColor;
            Gizmos.DrawLine(start, corner);
            Gizmos.DrawLine(corner, end);
            Gizmos.DrawSphere(start, blendDebugPointRadius);
            Gizmos.DrawSphere(corner, blendDebugPointRadius * 1.5f);
            Gizmos.DrawSphere(end, blendDebugPointRadius);

            DrawDepthRails(owner, boundary, start, corner);
            DrawDepthRails(target, connection.TargetEntryBoundary, corner, end);

            Handles.Label(start, $"{owner.name} / {boundary} : START");
            Handles.Label(corner, $"OUTSIDE CORNER\n{owner.name} -> {target.name}");
            Handles.Label(end, $"{target.name} / {connection.TargetEntryBoundary} : END");
#endif
        }

#if UNITY_EDITOR
        private void DrawDepthRails(
            MovementSpace owner,
            MovementSpace.Boundary entryBoundary,
            Vector3 pathStart,
            Vector3 pathEnd)
        {
            bool sideEntry =
                entryBoundary == MovementSpace.Boundary.SideLeft ||
                entryBoundary == MovementSpace.Boundary.SideRight;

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

            Gizmos.color = minSide.IsLimit ? limitColor : passableColor;
            Gizmos.DrawLine(startMin, endMin);
            Gizmos.DrawSphere(startMin, blendDebugPointRadius * 0.75f);
            Gizmos.DrawSphere(endMin, blendDebugPointRadius * 0.75f);

            Gizmos.color = maxSide.IsLimit ? limitColor : passableColor;
            Gizmos.DrawLine(startMax, endMax);
            Gizmos.DrawSphere(startMax, blendDebugPointRadius * 0.75f);
            Gizmos.DrawSphere(endMax, blendDebugPointRadius * 0.75f);

            // Cross-sections make the exact allowed depth interval visible at
            // both ends of this leg, especially where the two legs meet.
            Gizmos.color = blendDebugColor;
            Gizmos.DrawLine(startMin, startMax);
            Gizmos.DrawLine(endMin, endMax);
        }
#endif

        private void DrawAllBlendDebug(MovementSpace owner)
        {
            DrawBlendDebug(owner, MovementSpace.Boundary.DepthMin);
            DrawBlendDebug(owner, MovementSpace.Boundary.DepthMax);
            DrawBlendDebug(owner, MovementSpace.Boundary.SideLeft);
            DrawBlendDebug(owner, MovementSpace.Boundary.SideRight);
        }

        private void DrawBlendDebug(MovementSpace owner, MovementSpace.Boundary boundary)
        {
            DrawBlendConnection(owner, boundary);
        }
    }
}