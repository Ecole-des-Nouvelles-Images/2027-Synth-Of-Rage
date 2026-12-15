using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.Unit.Movement.Boundaries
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

        [FormerlySerializedAs("leftSide")] [SerializeField] private BoundarySide _leftSide;
        [FormerlySerializedAs("rightSide")] [SerializeField] private BoundarySide _rightSide;
        [FormerlySerializedAs("frontSide")] [SerializeField] private BoundarySide _frontSide;
        [FormerlySerializedAs("backSide")] [SerializeField] private BoundarySide _backSide;

        public BoundarySide LeftSide => _leftSide;
        public BoundarySide RightSide => _rightSide;
        public BoundarySide FrontSide => _frontSide;
        public BoundarySide BackSide => _backSide;

        public MSBoundary(Vector3 size)
        {
            Configure(size);
            _leftSide.IsLimit = true;
            _rightSide.IsLimit = true;
            _frontSide.IsLimit = true;
            _backSide.IsLimit = true;
        }

        /// <summary>
        /// Updates the default side coordinates from the MovementSpace dimensions.
        /// Existing limit/passable settings are preserved.
        /// </summary>
        public void Configure(Vector3 size)
        {
            Vector3 half = size * 0.5f;

            _leftSide.Position = new Vector3(-half.x, 0f, 0f);
            _rightSide.Position = new Vector3(half.x, 0f, 0f);
            _frontSide.Position = new Vector3(0f, 0f, -half.z);
            _backSide.Position = new Vector3(0f, 0f, half.z);
        }

        /// <summary>
        /// Clamps a local position against sides configured as hard limits.
        /// The returned value is still in MovementSpace local coordinates.
        /// </summary>
        public Vector3 BoundaryConstraintCalculation(Vector3 localPosition)
        {
            if (_leftSide.IsLimit)
                localPosition.x = Mathf.Max(localPosition.x, _leftSide.Position.x);

            if (_rightSide.IsLimit)
                localPosition.x = Mathf.Min(localPosition.x, _rightSide.Position.x);

            if (_frontSide.IsLimit)
                localPosition.z = Mathf.Max(localPosition.z, _frontSide.Position.z);

            if (_backSide.IsLimit)
                localPosition.z = Mathf.Min(localPosition.z, _backSide.Position.z);

            return localPosition;
        }

        public BoundarySide GetSide(MovementSpace.Boundary boundary)
        {
            switch (boundary)
            {
                case MovementSpace.Boundary.SideLeft: return _leftSide;
                case MovementSpace.Boundary.SideRight: return _rightSide;
                case MovementSpace.Boundary.DepthMin: return _frontSide;
                case MovementSpace.Boundary.DepthMax: return _backSide;
                default: return default;
            }
        }

        public void SetSide(MovementSpace.Boundary boundary, BoundarySide value)
        {
            switch (boundary)
            {
                case MovementSpace.Boundary.SideLeft: _leftSide = value; break;
                case MovementSpace.Boundary.SideRight: _rightSide = value; break;
                case MovementSpace.Boundary.DepthMin: _frontSide = value; break;
                case MovementSpace.Boundary.DepthMax: _backSide = value; break;
            }
        }
    }
}