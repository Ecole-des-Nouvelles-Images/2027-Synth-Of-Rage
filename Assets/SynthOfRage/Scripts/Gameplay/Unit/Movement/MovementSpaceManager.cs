#if UNITY_EDITOR
using UnityEditor;
#endif
using SynthOfRage.Scripts.Debug;
using SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Transitions;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces
{
    /// <summary>
    /// Scene-level visualization component for MovementSpaces.
    /// It does not bake data or participate in runtime transitions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MovementSpaceManager : MonoBehaviour
    {
        [Header("Scene Debug")]
        [SerializeField] private bool drawConnections = true;
        [SerializeField] private bool drawPlayerProgress = true;

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            MovementSpaceManagerCore.DrawDebugAll(drawConnections, drawPlayerProgress);
        }
#endif
    }

    /// <summary>
    /// Plain C# orchestration and diagnostic helpers.
    /// No component lifecycle and no gameplay ownership.
    /// </summary>
    public static class MovementSpaceManagerCore
    {
        public enum ConnectionStatus
        {
            Ready,
            Disabled,
            MissingTarget,
            SourceBoundaryIsLimit,
            InvalidBlendRange
        }

        public static ConnectionStatus GetConnectionStatus(
            MovementSpace source,
            MovementSpace.Boundary boundary)
        {
            if (source == null)
                return ConnectionStatus.MissingTarget;

            MovementSpaceConnection connection = source.GetConnection(boundary);
            if (connection == null || !connection.BlendEnabled)
                return ConnectionStatus.Disabled;

            if (connection.Target == null || connection.Target == source)
                return ConnectionStatus.MissingTarget;

            if (source.Boundaries == null || source.Boundaries.GetSide(boundary).IsLimit)
                return ConnectionStatus.SourceBoundaryIsLimit;

            if (connection.BlendCurve == null)
                return ConnectionStatus.InvalidBlendRange;

            return ConnectionStatus.Ready;
        }

        public static string GetStatusMessage(ConnectionStatus status)
        {
            switch (status)
            {
                case ConnectionStatus.Ready: return "READY";
                case ConnectionStatus.Disabled: return "DISABLED";
                case ConnectionStatus.MissingTarget: return "TARGET MISSING";
                case ConnectionStatus.SourceBoundaryIsLimit: return "SOURCE IS A LIMIT";
                case ConnectionStatus.InvalidBlendRange: return "INVALID BLEND";
                default: return "UNKNOWN";
            }
        }

#if UNITY_EDITOR
        public static void DrawDebugAll(bool drawConnections, bool drawPlayers)
        {
            if (!drawConnections && !drawPlayers)
                return;

            MovementSpace[] spaces = Object.FindObjectsByType<MovementSpace>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            for (int i = 0; i < spaces.Length; i++)
            {
                MovementSpace source = spaces[i];
                if (source == null)
                    continue;

                source.Debugger?.Draw(source, false);

                DrawConnection(source, MovementSpace.Boundary.DepthMin, drawConnections, drawPlayers);
                DrawConnection(source, MovementSpace.Boundary.DepthMax, drawConnections, drawPlayers);
                DrawConnection(source, MovementSpace.Boundary.SideLeft, drawConnections, drawPlayers);
                DrawConnection(source, MovementSpace.Boundary.SideRight, drawConnections, drawPlayers);
            }
        }

        public static void DrawConnection(
            MovementSpace source,
            MovementSpace.Boundary boundary,
            bool drawConnection,
            bool drawPlayers)
        {
            if (source == null || !IsConfigured(source, boundary))
                return;

            MovementSpaceConnection connection = source.GetConnection(boundary);
            MovementSpace target = connection.Target;

            if (!source.TryGetBlendCorridorPath(boundary, out Vector3[] points) ||
                points == null || points.Length < 2)
                return;

            if (drawConnection)
            {
                ConnectionStatus status = GetConnectionStatus(source, boundary);
                source.Debugger?.DrawBlendConnection(source, boundary);
                Gizmos.color = status == ConnectionStatus.Ready ? Color.green : Color.red;
                Handles.Label(points[1],
                    $"{source.name} [{boundary}] -> {target.name}\n{GetStatusMessage(status)}");
            }

            if (!drawPlayers)
                return;

            var players = source.InternalPlayer;
            for (int i = 0; i < players.Count; i++)
            {
                GameObject player = players[i];
                if (player == null)
                    continue;

                Vector3 localPosition = source.WorldToLocalPointCached(player.transform.position);
                float signedDistance = source.GetDistanceToBoundary(localPosition, boundary);

                // Prefer the player's owned transition. Fresh discovery deliberately
                // rejects positions beyond the geometric endpoint, while an active
                // transition must remain visible until the ownership handoff.
                bool hasBlend = source.TryGetActiveBlendRotation(
                    player,
                    out MovementSpaceTransitionBlender.BlendResult blend);

                if (!hasBlend)
                    hasBlend = source.TryGetBlendRotation(
                        boundary,
                        player.transform.position,
                        out blend);

                if (hasBlend && blend.SourceBoundary == boundary)
                {
                    Gizmos.color = Color.cyan;
                    Gizmos.DrawSphere(blend.CorridorPoint, 0.09f);
                    Gizmos.DrawLine(player.transform.position, blend.CorridorPoint);
                    Handles.Label(player.transform.position + Vector3.up * 0.3f,
                        $"Blend {blend.GeometricProgress:P0} | Curve {blend.Progress:P0} | Offset {blend.DistanceToCorridor:F2}");
                }
                else
                {
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawWireSphere(player.transform.position, 0.09f);
                    Handles.Label(player.transform.position + Vector3.up * 0.3f,
                        $"Outside blend | Boundary distance: {signedDistance:F2}");
                }
            }
        }

        public static bool IsConfigured(MovementSpace source, MovementSpace.Boundary boundary)
        {
            if (source == null)
                return false;

            MovementSpaceConnection connection = source.GetConnection(boundary);
            return connection != null &&
                   connection.BlendEnabled &&
                   connection.Target != null &&
                   connection.Target != source &&
                   connection.BlendCurve != null &&
                   source.Boundaries != null &&
                   !source.Boundaries.GetSide(boundary).IsLimit;
        }
#endif
    }

    /// <summary>
    /// Player-owned application of the rotation calculated by the transition blender.
    /// The receiver owns smoothing and writes its own Transform rotation.
    /// </summary>
    public interface IMovementSpaceRotationReceiver
    {
        void ApplyMovementSpaceRotation(
            Quaternion sourceRotation,
            Quaternion targetRotation,
            float blendProgress,
            float maxProgressSpeed,
            float deltaTime);

        void SetMovementSpaceRotation(Quaternion rotation);
    }

    /// <summary>Optional callback for controllers that cache their current MovementSpace.</summary>
    public interface IMovementSpaceParticipant
    {
        MovementSpace CurrentMovementSpace { get; }
        void OnMovementSpaceChanged(MovementSpace newMovementSpace);
    }
}