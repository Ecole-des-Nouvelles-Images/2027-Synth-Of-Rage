using System;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Boundaries
{
    /// <summary>
    /// Describes the four local-space sides of a MovementSpace.
    /// Position is stored relative to MovementSpace.CenterPos.
    /// </summary>
    [Serializable]
    public sealed class MSBoundary
    {
        [Serializable]
        public struct BoundarySide
        {
            public Vector3 Position;
            public bool IsLimit;

            public BoundarySide(Vector3 position, bool isLimit)
            {
                Position = position;
                IsLimit = isLimit;
            }
        }

        [SerializeField] private BoundarySide leftSide;
        [SerializeField] private BoundarySide rightSide;
        [SerializeField] private BoundarySide frontSide;
        [SerializeField] private BoundarySide backSide;

        public BoundarySide LeftSide => leftSide;
        public BoundarySide RightSide => rightSide;
        public BoundarySide FrontSide => frontSide;
        public BoundarySide BackSide => backSide;

        public MSBoundary(Vector3 size)
        {
            Configure(size);
            leftSide.IsLimit = true;
            rightSide.IsLimit = true;
            frontSide.IsLimit = true;
            backSide.IsLimit = true;
        }

        /// <summary>
        /// Updates the default side coordinates from the MovementSpace dimensions.
        /// Existing limit/passable settings are preserved.
        /// </summary>
        public void Configure(Vector3 size)
        {
            Vector3 half = size * 0.5f;

            leftSide.Position = new Vector3(-half.x, 0f, 0f);
            rightSide.Position = new Vector3(half.x, 0f, 0f);
            frontSide.Position = new Vector3(0f, 0f, -half.z);
            backSide.Position = new Vector3(0f, 0f, half.z);
        }

        /// <summary>
        /// Clamps a local position against sides configured as hard limits.
        /// The returned value is still in MovementSpace local coordinates.
        /// </summary>
        public Vector3 BoundaryConstraintCalculation(Vector3 localPosition)
        {
            if (leftSide.IsLimit)
                localPosition.x = Mathf.Max(localPosition.x, leftSide.Position.x);

            if (rightSide.IsLimit)
                localPosition.x = Mathf.Min(localPosition.x, rightSide.Position.x);

            if (frontSide.IsLimit)
                localPosition.z = Mathf.Max(localPosition.z, frontSide.Position.z);

            if (backSide.IsLimit)
                localPosition.z = Mathf.Min(localPosition.z, backSide.Position.z);

            return localPosition;
        }

        public BoundarySide GetSide(MovementSpace.Boundary boundary)
        {
            switch (boundary)
            {
                case MovementSpace.Boundary.SideLeft: return leftSide;
                case MovementSpace.Boundary.SideRight: return rightSide;
                case MovementSpace.Boundary.DepthMin: return frontSide;
                case MovementSpace.Boundary.DepthMax: return backSide;
                default: return default;
            }
        }

        public void SetSide(MovementSpace.Boundary boundary, BoundarySide value)
        {
            switch (boundary)
            {
                case MovementSpace.Boundary.SideLeft: leftSide = value; break;
                case MovementSpace.Boundary.SideRight: rightSide = value; break;
                case MovementSpace.Boundary.DepthMin: frontSide = value; break;
                case MovementSpace.Boundary.DepthMax: backSide = value; break;
            }
        }
    }
}