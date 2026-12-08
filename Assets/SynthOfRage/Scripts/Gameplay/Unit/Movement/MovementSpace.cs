using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Boundaries;
using SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Debug;
using SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Transitions;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces
{
    [DisallowMultipleComponent]
    public sealed class MovementSpace : MonoBehaviour
    {
        public enum Boundary
        {
            DepthMin,
            DepthMax,
            SideLeft,
            SideRight
        }

        [Header("Movement Space")]
        [SerializeField] private Vector3 centerPos;
        [SerializeField] private Vector3 size = new Vector3(10f, 2f, 7f);

        [Header("Players")]
        [SerializeField] private List<GameObject> internalPlayer = new List<GameObject>(4);

        [Header("Boundaries")]
        [SerializeField] private MSBoundary boundaries = new MSBoundary(new Vector3(10f, 2f, 7f));

        [Header("Connections")]
        [SerializeField] private MovementSpaceConnection depthMinConnection = new MovementSpaceConnection();
        [SerializeField] private MovementSpaceConnection depthMaxConnection = new MovementSpaceConnection();
        [SerializeField] private MovementSpaceConnection sideLeftConnection = new MovementSpaceConnection();
        [SerializeField] private MovementSpaceConnection sideRightConnection = new MovementSpaceConnection();

        [Header("Debug")]
        [SerializeField] private MovementSpaceDebugger debugger = new MovementSpaceDebugger();

        private readonly MovementSpaceTransitionBlender transitionBlender =
            new MovementSpaceTransitionBlender();

        // A player keeps the same outgoing boundary for the whole transition.
        // This prevents overlapping blend corridors from switching the rotation
        // target from one FixedUpdate to the next.
        private sealed class ActiveTransition
        {
            public Boundary SourceBoundary;
            public MovementSpace Target;
            public float NormalizedAlongBoundary;
            public float GeometricProgress;
        }

        private readonly Dictionary<GameObject, ActiveTransition> activeTransitions =
            new Dictionary<GameObject, ActiveTransition>();

        // Global exclusive ownership prevents overlapping trigger volumes from
        // registering one pawn in two MovementSpaces, even without a participant
        // implementation on the controlled GameObject.
        private static readonly Dictionary<GameObject, MovementSpace> PlayerOwners =
            new Dictionary<GameObject, MovementSpace>();

        // Immutable runtime snapshot: rebuilt only when the component is initialized/validated.
        private Matrix4x4 cachedWorldToLocal;
        private Matrix4x4 cachedLocalToWorld;
        private Vector3 cachedCenterWorld;
        private Quaternion cachedWorldRotation;
        private Vector3 cachedMin;
        private Vector3 cachedMax;
        private bool cachedLeftLimit;
        private bool cachedRightLimit;
        private bool cachedFrontLimit;
        private bool cachedBackLimit;
        private bool boundsCacheReady;

        public Vector3 CenterPos => centerPos;
        public Vector3 Size => size;
        public IReadOnlyList<GameObject> InternalPlayer => internalPlayer;
        public MSBoundary Boundaries => boundaries;
        public MovementSpaceDebugger Debugger => debugger;

        public MovementSpaceConnection DepthMinConnectionSettings => depthMinConnection;
        public MovementSpaceConnection DepthMaxConnectionSettings => depthMaxConnection;
        public MovementSpaceConnection SideLeftConnectionSettings => sideLeftConnection;
        public MovementSpaceConnection SideRightConnectionSettings => sideRightConnection;

        private void Awake()
        {
            EnsureRuntimeData();
        }

        private void OnValidate()
        {
            size.x = Mathf.Max(0.01f, size.x);
            size.y = Mathf.Max(0.01f, size.y);
            size.z = Mathf.Max(0.01f, size.z);

            EnsureRuntimeData();

            depthMinConnection.Validate();
            depthMaxConnection.Validate();
            sideLeftConnection.Validate();
            sideRightConnection.Validate();
        }

        private void EnsureRuntimeData()
        {
            if (internalPlayer == null)
                internalPlayer = new List<GameObject>(4);

            if (boundaries == null)
                boundaries = new MSBoundary(size);

            boundaries.Configure(size);
            RebuildBoundsCache();

            if (debugger == null)
                debugger = new MovementSpaceDebugger();

            if (depthMinConnection == null)
                depthMinConnection = new MovementSpaceConnection();

            if (depthMaxConnection == null)
                depthMaxConnection = new MovementSpaceConnection();

            if (sideLeftConnection == null)
                sideLeftConnection = new MovementSpaceConnection();

            if (sideRightConnection == null)
                sideRightConnection = new MovementSpaceConnection();
        }

        private void RebuildBoundsCache()
        {
            cachedWorldToLocal = transform.worldToLocalMatrix;
            cachedLocalToWorld = transform.localToWorldMatrix;
            cachedCenterWorld = cachedLocalToWorld.MultiplyPoint3x4(centerPos);
            cachedWorldRotation = transform.rotation;

            MSBoundary.BoundarySide left = boundaries.LeftSide;
            MSBoundary.BoundarySide right = boundaries.RightSide;
            MSBoundary.BoundarySide front = boundaries.FrontSide;
            MSBoundary.BoundarySide back = boundaries.BackSide;

            cachedMin = new Vector3(left.Position.x, float.NegativeInfinity, front.Position.z);
            cachedMax = new Vector3(right.Position.x, float.PositiveInfinity, back.Position.z);
            cachedLeftLimit = left.IsLimit;
            cachedRightLimit = right.IsLimit;
            cachedFrontLimit = front.IsLimit;
            cachedBackLimit = back.IsLimit;
            boundsCacheReady = true;
        }

        /// <summary>
        /// Runtime transition processing belongs to this MovementSpace, not the
        /// plain C# editor/debug manager.
        /// </summary>
        private void FixedUpdate()
        {
            ProcessRegisteredPlayers();
        }

        private void ProcessRegisteredPlayers()
        {
            for (int i = internalPlayer.Count - 1; i >= 0; i--)
            {
                GameObject player = internalPlayer[i];

                if (player == null)
                {
                    internalPlayer.RemoveAt(i);
                    continue;
                }

                // A player can overlap two MovementSpace trigger volumes.
                // Only its currently assigned space is allowed to drive rotation.
                // This prevents two FixedUpdates from fighting over the same Transform.
                IMovementSpaceParticipant participant =
                    player.GetComponent(typeof(IMovementSpaceParticipant)) as IMovementSpaceParticipant;

                if (participant != null &&
                    participant.CurrentMovementSpace != null &&
                    participant.CurrentMovementSpace != this)
                {
                    activeTransitions.Remove(player);
                    internalPlayer.RemoveAt(i);
                    continue;
                }

                IMovementSpaceRotationReceiver rotationReceiver =
                    player.GetComponent(typeof(IMovementSpaceRotationReceiver)) as IMovementSpaceRotationReceiver;

                if (!TryGetOrBeginTransition(
                        player,
                        out MovementSpaceTransitionBlender.BlendResult blendResult))
                {
                    // A connection without a usable blend remains traversable.
                    // Wait until the pawn has crossed the source opening AND
                    // entered the target's other hard bounds before transferring
                    // ownership. This avoids handing control to a target that
                    // would immediately clamp the pawn back out of its volume.
                    if (TryGetDirectConnectionCrossing(player, out MovementSpace directTarget))
                    {
                        rotationReceiver?.SetMovementSpaceRotation(directTarget.transform.rotation);
                        UnregisterPlayer(player);
                        participant?.OnMovementSpaceChanged(directTarget);
                        directTarget.RegisterPlayer(player);
                    }

                    continue;
                }

                // Rotation is calculated by the blender but applied by the
                // player controller through its dedicated receiver contract.
                // MovementSpace only orchestrates ownership and transition timing.

                rotationReceiver?.ApplyMovementSpaceRotation(
                    blendResult.Source.transform.rotation,
                    blendResult.Target.transform.rotation,
                    blendResult.Progress,
                    3f,
                    Time.fixedDeltaTime);

                if (activeTransitions.TryGetValue(player, out ActiveTransition progressState))
                    progressState.GeometricProgress = blendResult.GeometricProgress;

                // The transition ends at the end of the geometric blend corridor.
                // Do not teleport to the target boundary: the pawn has already
                // travelled continuously through the corridor, and snapping it
                // here can place it against the target's next hard constraint.
                if (blendResult.GeometricProgress >= 1f)
                {
                    MovementSpace target = blendResult.Target;
                    if (target == null)
                        continue;

                    // Reaching the geometric end of the blend is the handoff.
                    // Never wait for the pawn to satisfy the target's complete
                    // hard bounds while the source still owns and constrains it.
                    // The geometric corridor has reached its target endpoint.
                    // Rotation smoothing must never delay physical ownership transfer.
                    rotationReceiver?.SetMovementSpaceRotation(target.transform.rotation);

                    // Transfer in place: no teleport, no competing owner.
                    UnregisterPlayer(player);
                    participant?.OnMovementSpaceChanged(target);
                    target.RegisterPlayer(player);
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null)
                return;

            GameObject playerObject = other.attachedRigidbody != null
                ? other.attachedRigidbody.gameObject
                : other.transform.root.gameObject;

            RegisterPlayer(playerObject);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other == null)
                return;

            GameObject playerObject = other.attachedRigidbody != null
                ? other.attachedRigidbody.gameObject
                : other.transform.root.gameObject;

            // A player may leave the source trigger while still traversing its
            // outgoing blend corridor. Keep tracking it until the transition ends.
            if (activeTransitions.ContainsKey(playerObject))
                return;

            if (TryGetAnyBlendRotation(
                    playerObject.transform.position,
                    out MovementSpaceTransitionBlender.BlendResult blendResult) &&
                blendResult.Target != null)
                return;

            // Trigger exit may happen before FixedUpdate gets a chance to
            // complete a non-blended direct handoff. Retain source ownership
            // while the pawn is beyond a configured, passable connection.
            if (TryGetDirectConnectionCrossing(playerObject, out _, requireTargetBounds: false))
                return;

            UnregisterPlayer(playerObject);
        }

        public void RegisterPlayer(GameObject player)
        {
            if (player == null)
                return;

            // A pawn has exactly one MovementSpace owner at a time. Trigger
            // overlap cannot create a second registration or a competing blend.
            if (PlayerOwners.TryGetValue(player, out MovementSpace currentOwner) &&
                currentOwner != null && currentOwner != this)
                return;

            IMovementSpaceParticipant participant =
                player.GetComponent(typeof(IMovementSpaceParticipant)) as IMovementSpaceParticipant;

            if (participant != null &&
                participant.CurrentMovementSpace != null &&
                participant.CurrentMovementSpace != this)
                return;

            for (int i = 0; i < internalPlayer.Count; i++)
            {
                if (internalPlayer[i] == player)
                    return;
            }

            internalPlayer.Add(player);
            PlayerOwners[player] = this;
        }

        /// <summary>
        /// Finds a configured outgoing connection crossed by the pawn when no
        /// blend corridor is active. Ownership is transferred only once the pawn
        /// is also inside the target's hard bounds (with its entry side open).
        /// </summary>
        private bool TryGetDirectConnectionCrossing(
            GameObject player,
            out MovementSpace target,
            bool requireTargetBounds = true)
        {
            target = null;
            if (player == null)
                return false;

            Vector3 localPosition = WorldToLocalPointCached(player.transform.position);

            // Match the same deterministic boundary priority used by blend discovery.
            if (TryGetDirectConnectionCrossing(Boundary.DepthMin, localPosition, player.transform.position, requireTargetBounds, out target))
                return true;
            if (TryGetDirectConnectionCrossing(Boundary.DepthMax, localPosition, player.transform.position, requireTargetBounds, out target))
                return true;
            if (TryGetDirectConnectionCrossing(Boundary.SideLeft, localPosition, player.transform.position, requireTargetBounds, out target))
                return true;
            if (TryGetDirectConnectionCrossing(Boundary.SideRight, localPosition, player.transform.position, requireTargetBounds, out target))
                return true;

            return false;
        }

        private bool TryGetDirectConnectionCrossing(
            Boundary boundary,
            Vector3 localPosition,
            Vector3 worldPosition,
            bool requireTargetBounds,
            out MovementSpace target)
        {
            target = null;

            // A hard source boundary is never a traversable connection.
            if (boundaries.GetSide(boundary).IsLimit ||
                !IsPastBoundary(localPosition, boundary))
                return false;

            MovementSpaceConnection connection = GetConnection(boundary);
            MovementSpace candidate = connection != null ? connection.Target : null;
            if (candidate == null || candidate == this)
                return false;

            // The target entry boundary is temporarily treated as an opening.
            // Its remaining hard bounds must already contain the pawn; otherwise
            // the target's constraints could push the pawn back toward the source.
            if (requireTargetBounds &&
                !candidate.IsInsideHardBounds(worldPosition, connection.TargetEntryBoundary))
                return false;

            target = candidate;
            return true;
        }

        public void UnregisterPlayer(GameObject player)
        {
            if (player == null)
                return;

            activeTransitions.Remove(player);

            if (PlayerOwners.TryGetValue(player, out MovementSpace owner) && owner == this)
                PlayerOwners.Remove(player);

            for (int i = internalPlayer.Count - 1; i >= 0; i--)
            {
                if (internalPlayer[i] == player)
                    internalPlayer.RemoveAt(i);
            }
        }


        private bool TryGetOrBeginTransition(
            GameObject player,
            out MovementSpaceTransitionBlender.BlendResult result)
        {
            result = default;

            if (player == null)
                return false;

            Vector3 position = player.transform.position;

            if (activeTransitions.TryGetValue(player, out ActiveTransition active))
            {
                // Keep evaluating only the boundary selected at transition start.
                // If the player reverses out of the blend corridor, cancel the
                // transition and allow normal boundary discovery again.
                if (active.Target != null &&
                    TryGetBlendRotation(
                        active.SourceBoundary,
                        position,
                        out result,
                        allowPastEnd: true,
                        normalizedAlongBoundary: active.NormalizedAlongBoundary) &&
                    result.Target == active.Target)
                {
                    return true;
                }

                // Reversing past the source-side start cancels this directional
                // transition and restores the source reference orientation.
                // The player remains registered only here; the target cannot
                // acquire ownership until a later completed handoff.
                IMovementSpaceRotationReceiver rotationReceiver =
                    player.GetComponent(typeof(IMovementSpaceRotationReceiver)) as IMovementSpaceRotationReceiver;
                rotationReceiver?.SetMovementSpaceRotation(transform.rotation);
                activeTransitions.Remove(player);
            }

            if (!TryGetAnyBlendRotation(position, out result) ||
                result.Target == null ||
                result.Target == this)
                return false;

            active = new ActiveTransition
            {
                SourceBoundary = result.SourceBoundary,
                Target = result.Target,
                NormalizedAlongBoundary = GetBoundaryAlongProgress(result.SourceBoundary, position),
                GeometricProgress = result.GeometricProgress
            };

            activeTransitions[player] = active;
            return true;
        }

        public MovementSpaceConnection GetConnection(Boundary boundary)
        {
            switch (boundary)
            {
                case Boundary.DepthMin: return depthMinConnection;
                case Boundary.DepthMax: return depthMaxConnection;
                case Boundary.SideLeft: return sideLeftConnection;
                case Boundary.SideRight: return sideRightConnection;
                default: return null;
            }
        }

        public float GetMovementLength(Boundary boundary)
        {
            return boundary == Boundary.DepthMin || boundary == Boundary.DepthMax
                ? size.z
                : size.x;
        }

        public Vector3 GetBoundaryWorldPoint(Boundary boundary)
        {
            return GetBoundaryWorldPoint(boundary, 0.5f);
        }

        /// <summary>
        /// Returns a point on the complete boundary opening.
        /// normalizedAlongBoundary runs from front to back for side boundaries,
        /// and from left to right for depth boundaries.
        /// </summary>
        public Vector3 GetBoundaryWorldPoint(Boundary boundary, float normalizedAlongBoundary)
        {
            MSBoundary.BoundarySide side = boundaries.GetSide(boundary);
            Vector3 localPoint = centerPos + side.Position;
            float t = Mathf.Clamp01(normalizedAlongBoundary);

            if (boundary == Boundary.SideLeft || boundary == Boundary.SideRight)
            {
                localPoint.z = centerPos.z + Mathf.Lerp(
                    boundaries.FrontSide.Position.z,
                    boundaries.BackSide.Position.z,
                    t);
            }
            else
            {
                localPoint.x = centerPos.x + Mathf.Lerp(
                    boundaries.LeftSide.Position.x,
                    boundaries.RightSide.Position.x,
                    t);
            }

            return (boundsCacheReady ? cachedLocalToWorld : transform.localToWorldMatrix)
                .MultiplyPoint3x4(localPoint);
        }

        /// <summary>
        /// Gets the pawn's normalized position along a boundary's full opening.
        /// Uses the cached world-to-local matrix; no bounds are recalculated.
        /// </summary>
        public float GetBoundaryAlongProgress(Boundary boundary, Vector3 worldPosition)
        {
            Vector3 localPosition = WorldToLocalPointCached(worldPosition);
            float min;
            float max;
            float value;

            if (boundary == Boundary.SideLeft || boundary == Boundary.SideRight)
            {
                min = centerPos.z + boundaries.FrontSide.Position.z;
                max = centerPos.z + boundaries.BackSide.Position.z;
                value = localPosition.z;
            }
            else
            {
                min = centerPos.x + boundaries.LeftSide.Position.x;
                max = centerPos.x + boundaries.RightSide.Position.x;
                value = localPosition.x;
            }

            float span = max - min;
            if (Mathf.Abs(span) <= Mathf.Epsilon)
                return 0.5f;

            return Mathf.Clamp01((value - min) / span);
        }

        /// <summary>
        /// Converts a world position using the immutable bounds snapshot.
        /// This avoids asking Transform for a fresh inverse matrix every physics tick.
        /// </summary>
        public Vector3 WorldToLocalPointCached(Vector3 worldPosition)
        {
            if (!boundsCacheReady)
                RebuildBoundsCache();

            return cachedWorldToLocal.MultiplyPoint3x4(worldPosition);
        }

        public Vector3 GetInsideDirection(Boundary boundary)
        {
            switch (boundary)
            {
                case Boundary.DepthMin: return transform.forward;
                case Boundary.DepthMax: return -transform.forward;
                case Boundary.SideLeft: return transform.right;
                case Boundary.SideRight: return -transform.right;
                default: return Vector3.zero;
            }
        }

        public float GetDistanceToBoundary(Vector3 localPosition, Boundary boundary)
        {
            Vector3 centered = localPosition - centerPos;
            MSBoundary.BoundarySide side = boundaries.GetSide(boundary);

            switch (boundary)
            {
                case Boundary.DepthMin: return centered.z - side.Position.z;
                case Boundary.DepthMax: return side.Position.z - centered.z;
                case Boundary.SideLeft: return centered.x - side.Position.x;
                case Boundary.SideRight: return side.Position.x - centered.x;
                default: return 0f;
            }
        }

        public bool IsPastBoundary(Vector3 localPosition, Boundary boundary)
        {
            Vector3 centered = localPosition - centerPos;
            MSBoundary.BoundarySide side = boundaries.GetSide(boundary);

            switch (boundary)
            {
                case Boundary.DepthMin: return centered.z < side.Position.z;
                case Boundary.DepthMax: return centered.z > side.Position.z;
                case Boundary.SideLeft: return centered.x < side.Position.x;
                case Boundary.SideRight: return centered.x > side.Position.x;
                default: return false;
            }
        }

        /// <summary>
        /// Checks only the cached depth limits. Used by side transitions, where
        /// depth is perpendicular to the transition direction and must remain bounded.
        /// </summary>
        public bool IsWithinDepthLimits(Vector3 worldPosition)
        {
            if (!boundsCacheReady)
                RebuildBoundsCache();

            Vector3 localPosition = cachedWorldToLocal.MultiplyPoint3x4(worldPosition) - centerPos;
            const float tolerance = 0.001f;

            if (cachedFrontLimit && localPosition.z < cachedMin.z - tolerance) return false;
            if (cachedBackLimit && localPosition.z > cachedMax.z + tolerance) return false;

            return true;
        }

        /// <summary>
        /// Returns whether a world position is inside every hard boundary.
        /// Passable connection sides are deliberately ignored.
        /// </summary>
        public bool IsInsideHardBounds(Vector3 worldPosition)
        {
            return IsInsideHardBounds(worldPosition, null);
        }

        /// <summary>
        /// Checks hard bounds while treating the transition entry side as an open passage.
        /// </summary>
        private bool IsInsideHardBounds(Vector3 worldPosition, Boundary? openBoundary)
        {
            if (!boundsCacheReady)
                RebuildBoundsCache();

            Vector3 localPosition = cachedWorldToLocal.MultiplyPoint3x4(worldPosition) - centerPos;
            const float tolerance = 0.001f;

            if (cachedLeftLimit && openBoundary != Boundary.SideLeft &&
                localPosition.x < cachedMin.x - tolerance) return false;
            if (cachedRightLimit && openBoundary != Boundary.SideRight &&
                localPosition.x > cachedMax.x + tolerance) return false;
            if (cachedFrontLimit && openBoundary != Boundary.DepthMin &&
                localPosition.z < cachedMin.z - tolerance) return false;
            if (cachedBackLimit && openBoundary != Boundary.DepthMax &&
                localPosition.z > cachedMax.z + tolerance) return false;

            return true;
        }

        /// <summary>
        /// Returns a world-space constrained position. This method does not move a Transform.
        /// The source constraints are bypassed only after a completed blend while
        /// the pawn is entering the target's hard bounds.
        /// </summary>
        public Vector3 BoundaryConstraintCalculation(Vector3 worldPosition, GameObject player)
        {
            if (player != null &&
                activeTransitions.TryGetValue(player, out ActiveTransition active) &&
                active.Target != null)
            {
                // The transition is a temporary side-scrolling plane between
                // the two authored MovementSpaces. Constrain only its depth axis;
                // never intersect two complete boxes, which can be incompatible
                // when their orientations differ.
                return ConstrainToIntermediatePlane(worldPosition, active);
            }

            return BoundaryConstraintCalculation(worldPosition);
        }

        private Vector3 ConstrainToIntermediatePlane(
            Vector3 worldPosition,
            ActiveTransition active)
        {
            MovementSpace target = active.Target;
            if (target == null)
                return worldPosition;

            if (!TryGetBlendRotation(
                    active.SourceBoundary,
                    worldPosition,
                    out MovementSpaceTransitionBlender.BlendResult corridor,
                    allowPastEnd: true,
                    normalizedAlongBoundary: active.NormalizedAlongBoundary) ||
                corridor.Target != target)
            {
                return ConstrainToBounds(worldPosition, active.SourceBoundary);
            }

            Vector3 startPoint = corridor.WorldStart;
            Vector3 corner = corridor.WorldCorner;
            Vector3 endPoint = corridor.WorldEnd;
            startPoint.y = 0f;
            corner.y = 0f;
            endPoint.y = 0f;

            Vector3 sourceTravel = (corner - startPoint).normalized;
            Vector3 targetTravel = (endPoint - corner).normalized;
            if (sourceTravel.sqrMagnitude <= 0.0001f ||
                targetTravel.sqrMagnitude <= 0.0001f)
                return worldPosition;

            float firstLength = Vector3.Distance(startPoint, corner);
            float secondLength = Vector3.Distance(corner, endPoint);
            float totalLength = firstLength + secondLength;
            if (totalLength <= 0.0001f)
                return worldPosition;

            Vector3 flatPosition = worldPosition;
            flatPosition.y = 0f;

            float firstAlong = Mathf.Clamp(
                Vector3.Dot(flatPosition - startPoint, sourceTravel),
                0f,
                firstLength);
            Vector3 firstPoint = startPoint + sourceTravel * firstAlong;
            float firstError = (flatPosition - firstPoint).sqrMagnitude;

            float secondAlong = Mathf.Clamp(
                Vector3.Dot(flatPosition - corner, targetTravel),
                0f,
                secondLength);
            Vector3 secondPoint = corner + targetTravel * secondAlong;
            float secondError = (flatPosition - secondPoint).sqrMagnitude;

            // Switch the active cross-section at the actual corner plane.
            // Choosing the Euclidean-nearest leg creates a diagonal bisector:
            // near the outside elbow, the source leg can remain selected well
            // after the pawn has crossed the corner, extending its depth limits
            // into the target leg (and vice versa). The signed coordinate along
            // the outgoing leg gives the transition a finite, deterministic
            // handoff at the corner instead of that overlapping region.
            float secondAlongFromCorner = Vector3.Dot(flatPosition - corner, targetTravel);
            bool useSecondLeg = secondAlongFromCorner >= 0f;
            Vector3 pathPoint = useSecondLeg ? secondPoint : firstPoint;
            Vector3 pathTangent = useSecondLeg ? targetTravel : sourceTravel;

            bool sourceSideEntry =
                active.SourceBoundary == Boundary.SideLeft ||
                active.SourceBoundary == Boundary.SideRight;
            bool targetSideEntry =
                corridor.TargetBoundary == Boundary.SideLeft ||
                corridor.TargetBoundary == Boundary.SideRight;

            Vector3 sourceAxis = sourceSideEntry
                ? cachedWorldRotation * Vector3.forward
                : cachedWorldRotation * Vector3.right;
            Vector3 targetAxis = targetSideEntry
                ? target.cachedWorldRotation * Vector3.forward
                : target.cachedWorldRotation * Vector3.right;

            MSBoundary.BoundarySide sourceMin = sourceSideEntry
                ? boundaries.FrontSide
                : boundaries.LeftSide;
            MSBoundary.BoundarySide sourceMax = sourceSideEntry
                ? boundaries.BackSide
                : boundaries.RightSide;
            MSBoundary.BoundarySide targetMin = targetSideEntry
                ? target.boundaries.FrontSide
                : target.boundaries.LeftSide;
            MSBoundary.BoundarySide targetMax = targetSideEntry
                ? target.boundaries.BackSide
                : target.boundaries.RightSide;

            Vector3 sourceMinPlane = cachedCenterWorld + sourceAxis *
                (sourceSideEntry ? sourceMin.Position.z : sourceMin.Position.x);
            Vector3 sourceMaxPlane = cachedCenterWorld + sourceAxis *
                (sourceSideEntry ? sourceMax.Position.z : sourceMax.Position.x);
            Vector3 targetMinPlane = target.cachedCenterWorld + targetAxis *
                (targetSideEntry ? targetMin.Position.z : targetMin.Position.x);
            Vector3 targetMaxPlane = target.cachedCenterWorld + targetAxis *
                (targetSideEntry ? targetMax.Position.z : targetMax.Position.x);

            bool targetAxisFlipped = Vector3.Dot(sourceAxis, targetAxis) < 0f;
            bool targetMinLimit = targetMin.IsLimit;
            bool targetMaxLimit = targetMax.IsLimit;

            if (targetAxisFlipped)
            {
                Vector3 planeSwap = targetMinPlane;
                targetMinPlane = targetMaxPlane;
                targetMaxPlane = planeSwap;

                bool limitSwap = targetMinLimit;
                targetMinLimit = targetMaxLimit;
                targetMaxLimit = limitSwap;
            }

            // Keep each MovementSpace's own depth limits on its corresponding
            // orthogonal leg. Interpolating the two cross-sections along the
            // diagonal between spaces can close the passage at the outside elbow.
            Vector3 minPlane = useSecondLeg ? targetMinPlane : sourceMinPlane;
            Vector3 maxPlane = useSecondLeg ? targetMaxPlane : sourceMaxPlane;
            bool minIsLimit = useSecondLeg ? targetMinLimit : sourceMin.IsLimit;
            bool maxIsLimit = useSecondLeg ? targetMaxLimit : sourceMax.IsLimit;

            Vector3 depthAxis = useSecondLeg ? targetAxis : sourceAxis;
            Vector3 segmentNormal = new Vector3(-pathTangent.z, 0f, pathTangent.x);
            if (Vector3.Dot(depthAxis, segmentNormal) < 0f)
                depthAxis = -depthAxis;

            Vector3 minOffset = minPlane - pathPoint;
            Vector3 maxOffset = maxPlane - pathPoint;
            minOffset.y = 0f;
            maxOffset.y = 0f;

            float minDepth = Vector3.Dot(minOffset, depthAxis);
            float maxDepth = Vector3.Dot(maxOffset, depthAxis);

            if (minDepth > maxDepth)
            {
                float swap = minDepth;
                minDepth = maxDepth;
                maxDepth = swap;

                bool limitSwap = minIsLimit;
                minIsLimit = maxIsLimit;
                maxIsLimit = limitSwap;
            }

            Vector3 positionOffset = flatPosition - pathPoint;
            float depth = Vector3.Dot(positionOffset, depthAxis);

            if (minIsLimit)
                depth = Mathf.Max(depth, minDepth);
            if (maxIsLimit)
                depth = Mathf.Min(depth, maxDepth);

            Vector3 constrainedPosition = pathPoint + depthAxis * depth;
            constrainedPosition.y = worldPosition.y;
            return constrainedPosition;
        }

        private Vector3 ConstrainToBounds(Vector3 worldPosition, Boundary? openBoundary)
        {
            if (!boundsCacheReady)
                RebuildBoundsCache();

            Vector3 localPosition = cachedWorldToLocal.MultiplyPoint3x4(worldPosition) - centerPos;

            if (cachedLeftLimit && openBoundary != Boundary.SideLeft)
                localPosition.x = Mathf.Max(localPosition.x, cachedMin.x);
            if (cachedRightLimit && openBoundary != Boundary.SideRight)
                localPosition.x = Mathf.Min(localPosition.x, cachedMax.x);
            if (cachedFrontLimit && openBoundary != Boundary.DepthMin)
                localPosition.z = Mathf.Max(localPosition.z, cachedMin.z);
            if (cachedBackLimit && openBoundary != Boundary.DepthMax)
                localPosition.z = Mathf.Min(localPosition.z, cachedMax.z);

            return cachedLocalToWorld.MultiplyPoint3x4(localPosition + centerPos);
        }

        private Boundary GetOppositeBoundary(Boundary boundary)
        {
            switch (boundary)
            {
                case Boundary.DepthMin: return Boundary.DepthMax;
                case Boundary.DepthMax: return Boundary.DepthMin;
                case Boundary.SideLeft: return Boundary.SideRight;
                case Boundary.SideRight: return Boundary.SideLeft;
                default: return boundary;
            }
        }

        /// <summary>
        /// Returns a world-space constrained position. This method does not move a Transform.
        /// </summary>
        public Vector3 BoundaryConstraintCalculation(Vector3 worldPosition)
        {
            if (!boundsCacheReady)
                RebuildBoundsCache();

            Vector3 localPosition = cachedWorldToLocal.MultiplyPoint3x4(worldPosition) - centerPos;

            if (cachedLeftLimit) localPosition.x = Mathf.Max(localPosition.x, cachedMin.x);
            if (cachedRightLimit) localPosition.x = Mathf.Min(localPosition.x, cachedMax.x);
            if (cachedFrontLimit) localPosition.z = Mathf.Max(localPosition.z, cachedMin.z);
            if (cachedBackLimit) localPosition.z = Mathf.Min(localPosition.z, cachedMax.z);

            return cachedLocalToWorld.MultiplyPoint3x4(localPosition + centerPos);
        }

        /// <summary>
        /// Returns the transition rotation for a position if it lies inside a configured blend.
        /// </summary>
        public bool TryGetBlendRotation(
            Boundary sourceBoundary,
            Vector3 worldPosition,
            out MovementSpaceTransitionBlender.BlendResult result,
            bool allowPastEnd = false,
            float normalizedAlongBoundary = -1f)
        {
            return transitionBlender.BlendingCalculation(
                this,
                sourceBoundary,
                worldPosition,
                out result,
                allowPastEnd,
                normalizedAlongBoundary);
        }

        /// <summary>
        /// Evaluates the transition currently owned by this MovementSpace for a player.
        /// Unlike fresh discovery, this keeps the original boundary and along-boundary
        /// coordinate and remains valid through the target endpoint until ownership handoff.
        /// </summary>
        public bool TryGetActiveBlendRotation(
            GameObject player,
            out MovementSpaceTransitionBlender.BlendResult result)
        {
            result = default;

            if (player == null ||
                !activeTransitions.TryGetValue(player, out ActiveTransition active) ||
                active == null ||
                active.Target == null)
                return false;

            return TryGetBlendRotation(
                       active.SourceBoundary,
                       player.transform.position,
                       out result,
                       allowPastEnd: true,
                       normalizedAlongBoundary: active.NormalizedAlongBoundary) &&
                   result.Target == active.Target;
        }

        public bool TryGetBlendCorridorPath(
            Boundary sourceBoundary,
            out Vector3[] points)
        {
            return transitionBlender.TryGetCorridorPath(this, sourceBoundary, out points);
        }

        public bool TryGetAnyBlendRotation(
            Vector3 worldPosition,
            out MovementSpaceTransitionBlender.BlendResult result)
        {
            if (!boundaries.FrontSide.IsLimit &&
                TryGetBlendRotation(Boundary.DepthMin, worldPosition, out result))
                return true;

            if (!boundaries.BackSide.IsLimit &&
                TryGetBlendRotation(Boundary.DepthMax, worldPosition, out result))
                return true;

            if (!boundaries.LeftSide.IsLimit &&
                TryGetBlendRotation(Boundary.SideLeft, worldPosition, out result))
                return true;

            if (!boundaries.RightSide.IsLimit &&
                TryGetBlendRotation(Boundary.SideRight, worldPosition, out result))
                return true;

            result = default;
            return false;
        }

    }
}