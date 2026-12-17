using System.Collections;
using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Common.Modules;
using UnityEngine;
using UnityEngine.Serialization;
using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;

namespace SynthOfRage.Scripts.Gameplay.Unit.Movement.Triggers
{
    /// <summary>
    /// Respawns each Avatar entering this trigger independently.
    /// Movement and state execution are suspended without disabling the Avatar
    /// component, so its MovementSpace registration remains intact.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class FallingPlayerTrigger : MonoBehaviour
    {
        [Header("Respawn")]
        [FormerlySerializedAs("respawnPoint")]
        [Tooltip("Point de réapparition. Placez un Transform enfant du trigger.")]
        [SerializeField] private Transform _respawnPoint;

        [FormerlySerializedAs("respawnDuration")]
        [Tooltip("Durée pendant laquelle le joueur reste immobilisé et invulnérable.")]
        [Min(0f)]
        [SerializeField] private float _respawnDuration = 1.5f;

        [FormerlySerializedAs("preservePlayerRotation")]
        [Tooltip("Conserver la rotation actuelle du joueur au respawn.")]
        [SerializeField] private bool _preservePlayerRotation;

        [Header("Damage")]
        [FormerlySerializedAs("damage")]
        [Min(0)]
        [SerializeField] private int _damage = 10;

        [Header("Blink")]
        [FormerlySerializedAs("blinkPlayer")]
        [SerializeField] private bool _blinkPlayer = true;

        [FormerlySerializedAs("blinkInterval")]
        [Min(0.01f)]
        [SerializeField] private float _blinkInterval = 0.1f;

        [FormerlySerializedAs("blinkIgnoresTimeScale")]
        [SerializeField] private bool _blinkIgnoresTimeScale = true;

        [Header("Detection")]
        [FormerlySerializedAs("triggerVolume")]
        [SerializeField] private Collider _triggerVolume;

        [FormerlySerializedAs("allowRetriggerAfterExit")]
        [SerializeField] private bool _allowRetriggerAfterExit = true;

        [Header("Debug")]
        [FormerlySerializedAs("showDebugLogs")]
        [SerializeField] private bool _showDebugLogs;

        private readonly Dictionary<Avatar, RespawnState> _activePlayers = new();
        private readonly HashSet<Avatar> _playersBeingProcessed = new();
        private readonly HashSet<Avatar> _playersInside = new();

        private void Awake()
        {
            if (_triggerVolume == null)
                _triggerVolume = GetComponent<Collider>();

            if (_respawnPoint == null)
                FindRespawnPoint();

            if (_triggerVolume != null)
                _triggerVolume.isTrigger = true;

            if (_respawnPoint == null)
                UnityEngine.Debug.LogError($"[{nameof(FallingPlayerTrigger)}] {name}: RespawnPoint manquant.", this);
        }

        private void Reset()
        {
            _triggerVolume = GetComponent<Collider>();
            if (_triggerVolume != null)
                _triggerVolume.isTrigger = true;

            FindRespawnPoint();
        }

        private void OnValidate()
        {
            if (_triggerVolume == null)
                _triggerVolume = GetComponent<Collider>();

            _respawnDuration = Mathf.Max(0f, _respawnDuration);
            _damage = Mathf.Max(0, _damage);
            _blinkInterval = Mathf.Max(0.01f, _blinkInterval);
        }

        private void FindRespawnPoint()
        {
            Transform point = transform.Find("RespawnPoint");
            if (point != null)
                _respawnPoint = point;
        }

        private void OnTriggerEnter(Collider other)
        {
            TryProcessPlayer(other);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!_allowRetriggerAfterExit)
                return;

            Avatar avatar = other.GetComponentInParent<Avatar>();
            if (avatar == null || HasOtherColliderInside(avatar, other))
                return;

            _playersInside.Remove(avatar);

            if (_showDebugLogs)
                UnityEngine.Debug.Log($"[{nameof(FallingPlayerTrigger)}] {avatar.name}: sortie du trigger.", this);
        }

        private void TryProcessPlayer(Collider other)
        {
            Avatar avatar = other.GetComponentInParent<Avatar>();
            if (avatar == null || !avatar.isActiveAndEnabled)
                return;

            if (_playersBeingProcessed.Contains(avatar) || !_playersInside.Add(avatar))
                return;

            if (_respawnPoint == null)
            {
                UnityEngine.Debug.LogError($"[{nameof(FallingPlayerTrigger)}] {name}: RespawnPoint manquant.", this);
                _playersInside.Remove(avatar);
                return;
            }

            StartCoroutine(ProcessFallingPlayer(avatar));
        }

        private IEnumerator ProcessFallingPlayer(Avatar avatar)
        {
            if (avatar == null)
                yield break;

            _playersBeingProcessed.Add(avatar);

            HealthModule health = avatar.GetComponent<HealthModule>();

            if (health == null)
                health = avatar.GetComponentInChildren<HealthModule>(true);

            SpriteRenderer[] renderers = avatar.GetComponentsInChildren<SpriteRenderer>(true);

            RespawnState state = new()
            {
                Avatar = avatar,
                Health = health,
                OriginalRotation = avatar.transform.rotation,
                Renderers = renderers,
                RendererWasEnabled = new bool[renderers.Length]
            };

            for (int i = 0; i < renderers.Length; i++)
                state.RendererWasEnabled[i] = renderers[i] != null && renderers[i].enabled;

            _activePlayers[avatar] = state;

            // Keep the FSM running, but freeze all physical locomotion and gravity during flickering.
            avatar.SetMovementLocked(true);
            avatar.CancelMovementImmediately();

            // Apply damage before granting this trigger's temporary invulnerability.
            if (health != null && _damage > 0)
            {
                int appliedDamage = health.TakeDamage(_damage);

                if (_showDebugLogs)
                    UnityEngine.Debug.Log($"[{nameof(FallingPlayerTrigger)}] {avatar.name}: dégâts appliqués = {appliedDamage}.", this);
            }
            else if (health == null && _damage > 0 && _showDebugLogs)
            {
                UnityEngine.Debug.LogWarning($"[{nameof(FallingPlayerTrigger)}] {avatar.name}: HealthModule introuvable, dégâts ignorés.", avatar);
            }

            if (health != null && !health.IsAttackInvincible)
            {
                health.EnableAttackInvincibility();
                state.EnabledInvincibilityByTrigger = true;
            }

            // Teleport directly; neither the CharacterController nor the FSM is suspended.
            avatar.transform.SetPositionAndRotation(
                _respawnPoint.position,
                _preservePlayerRotation ? state.OriginalRotation : _respawnPoint.rotation);

            // The FSM stays enabled. Clear any velocity/input state once more after teleport.
            avatar.CancelMovementImmediately();
            Physics.SyncTransforms();

            if (_showDebugLogs)
                UnityEngine.Debug.Log($"[{nameof(FallingPlayerTrigger)}] {avatar.name}: téléporté. Respawn {_respawnDuration:F2}s.", this);

            float elapsed = 0f;
            float nextBlink = _blinkInterval;
            bool visible = true;

            while (elapsed < _respawnDuration)
            {
                elapsed += _blinkIgnoresTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;

                if (_blinkPlayer && elapsed >= nextBlink)
                {
                    visible = !visible;
                    nextBlink = elapsed + _blinkInterval;

                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] != null)
                            renderers[i].enabled = visible && state.RendererWasEnabled[i];
                    }
                }

                yield return null;
            }

            // Restore locomotion only after the final flicker has ended.
            if (avatar != null)
                avatar.SetMovementLocked(false);

            RestorePlayerState(state);
            _activePlayers.Remove(avatar);
            _playersBeingProcessed.Remove(avatar);

            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            if (avatar != null && _allowRetriggerAfterExit && !HasOtherColliderInside(avatar, null))
                _playersInside.Remove(avatar);

            if (_showDebugLogs && avatar != null)
                UnityEngine.Debug.Log($"[{nameof(FallingPlayerTrigger)}] {avatar.name}: respawn terminé.", this);
        }

        private void RestorePlayerState(RespawnState state)
        {
            if (state == null)
                return;

            if (state.Renderers != null)
            {
                for (int i = 0; i < state.Renderers.Length; i++)
                {
                    if (state.Renderers[i] != null)
                        state.Renderers[i].enabled = state.RendererWasEnabled[i];
                }
            }

            if (state.Avatar != null)
                state.Avatar.SetMovementLocked(false);

            if (state.EnabledInvincibilityByTrigger && state.Health != null)
                state.Health.DisableAttackInvincibility();
        }

        private bool HasOtherColliderInside(Avatar avatar, Collider exitingCollider)
        {
            if (avatar == null || _triggerVolume == null)
                return false;

            Collider[] colliders = avatar.GetComponentsInChildren<Collider>(true);

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider candidate = colliders[i];

                if (candidate == null ||
                    candidate == exitingCollider ||
                    !candidate.enabled ||
                    !candidate.gameObject.activeInHierarchy)
                    continue;

                if (_triggerVolume.bounds.Intersects(candidate.bounds))
                    return true;
            }

            return false;
        }

        private void OnDisable()
        {
            StopAllCoroutines();

            foreach (KeyValuePair<Avatar, RespawnState> entry in _activePlayers)
                RestorePlayerState(entry.Value);

            _activePlayers.Clear();
            _playersBeingProcessed.Clear();
            _playersInside.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            Transform point = _respawnPoint != null ? _respawnPoint : transform.Find("RespawnPoint");
            if (point == null)
                return;

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(point.position, 0.25f);
            Gizmos.DrawLine(point.position, point.position + point.forward * 0.75f);
        }

        private sealed class RespawnState
        {
            public Avatar Avatar;

            public HealthModule Health;
            public bool EnabledInvincibilityByTrigger;

            public Quaternion OriginalRotation;

            public SpriteRenderer[] Renderers;
            public bool[] RendererWasEnabled;
        }
    }
}
