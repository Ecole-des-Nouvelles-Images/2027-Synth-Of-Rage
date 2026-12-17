using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Managers;
using SynthOfRage.Scripts.Utilities.Render;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;
using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;

namespace SynthOfRage.Scripts.Gameplay.Unit.Movement.Triggers
{
    /// <summary>
    /// Trigger d'ascenseur :
    /// 1) La détection des Avatars actifs est effectuée via PlayerManager.
    /// 2) Selon le Detection Mode :
    /// - AllPlayersInside : attend que tous les Avatars actifs soient dedans.
    /// - FirstPlayerEnters : déclenche dès qu'au moins un Avatar actif entre.
    /// Un délai optionnel s'écoule (annulé si la condition n'est plus remplie),
    /// puis l'animation de l'ascenseur et les événements sont déclenchés.
    /// 3) Au début du déplacement (Animation Event B), chaque Avatar présent
    /// est transporté avec le déplacement de la cabine via son CharacterController.
    /// 4) À l'arrivée (Animation Event C), le transport est arrêté.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public class AllPlayersTrigger : MonoBehaviour
    {
        public enum DetectionMode
        {
            [InspectorName("All Players Inside")]
            AllPlayersInside,

            [InspectorName("First Player Enters")]
            FirstPlayerEnters
        }

        [FormerlySerializedAs("playerManager")]
        [Header("References")]
        [SerializeField] private PlayerManager _playerManager;
        [FormerlySerializedAs("triggerVolume")] [SerializeField] private Collider _triggerVolume;

        [FormerlySerializedAs("detectionMode")]
        [Header("Detection")]
        [Tooltip("All Players Inside : attend tous les Avatars actifs. First Player Enters : déclenche dès qu'un Avatar actif entre.")]
        [SerializeField] private DetectionMode _detectionMode = DetectionMode.AllPlayersInside;

        [FormerlySerializedAs("detectionPointOverride")]
        [Tooltip("Optionnel : offset local appliqué à la position racine de chaque Avatar pour le test d'appartenance.")]
        [SerializeField] private Transform _detectionPointOverride;

        [FormerlySerializedAs("refreshInterval")]
        [Min(0f)]
        [SerializeField] private float _refreshInterval = 0.05f;

        [FormerlySerializedAs("boundsTolerance")]
        [Min(0f)]
        [SerializeField] private float _boundsTolerance = 0.02f;

        [FormerlySerializedAs("activationDelay")]
        [Header("Activation Delay")]
        [Tooltip("Délai entre la condition remplie et le déclenchement. Annulé si la condition n'est plus remplie. 0 = immédiat.")]
        [Min(0f)]
        [SerializeField] private float _activationDelay = 1f;

        [FormerlySerializedAs("delayIgnoresTimeScale")]
        [Tooltip("Si coché, le délai ignore Time.timeScale.")]
        [SerializeField] private bool _delayIgnoresTimeScale;

        [FormerlySerializedAs("movementSpaces")]
        [Header("Movement Spaces")]
        [Tooltip("Liste des Movement Spaces sélectionnables depuis les Animation Events. L'index 0 correspond au premier élément.")]
        [SerializeField] private MovementSpace[] _movementSpaces;

        [FormerlySerializedAs("carryPlayersWhileInside")]
        [Header("Carry (Ascenseur / Plateforme mouvante)")]
        [Tooltip("Si coché, chaque Avatar présent au début du déplacement est transporté avec la cabine.")]
        [SerializeField] private bool _carryPlayersWhileInside = true;

        [FormerlySerializedAs("playerCarryTarget")]
        [Tooltip("Transform animé de la cabine. Si vide, le transform de ce GameObject est utilisé.")]
        [SerializeField] private Transform _playerCarryTarget;

        [FormerlySerializedAs("stopCarryingOnExit")]
        [Tooltip("Arrête le transport d'un Avatar quand il sort du trigger.")]
        [SerializeField] private bool _stopCarryingOnExit = true;

        [FormerlySerializedAs("triggerOnce")]
        [Header("Behaviour")]
        [Tooltip("Si coché, le trigger ne peut s'activer qu'une seule fois pendant la session, même si les joueurs sortent puis reviennent ou si le composant est réactivé.")]
        [SerializeField] private bool _triggerOnce;

        [FormerlySerializedAs("repeatWhileAllInside")]
        [Tooltip("Répète l'événement tant que la condition reste remplie. Ignoré si Trigger Once est activé.")]
        [SerializeField] private bool _repeatWhileAllInside;

        [FormerlySerializedAs("repeatInterval")]
        [Min(0.05f)]
        [SerializeField] private float _repeatInterval = 1f;

        [FormerlySerializedAs("targetAnimator")]
        [Header("Animation (optional)")]
        [SerializeField] private Animator _targetAnimator;

        [FormerlySerializedAs("animatorTriggerName")]
        [Tooltip("Animator Trigger déclenché après le délai, quand la condition est remplie.")]
        [SerializeField] private string _animatorTriggerName = "AllPlayersInside";

        [FormerlySerializedAs("animatorBoolName")]
        [Tooltip("Optionnel : Animator Bool vrai tant que la condition est remplie.")]
        [SerializeField] private string _animatorBoolName = "";

        [FormerlySerializedAs("onAllPlayersInside")]
        [Header("Events")]
        [Tooltip("Déclenché après le délai d'activation.")]
        [SerializeField] private UnityEvent _onAllPlayersInside;

        [FormerlySerializedAs("onNotAllPlayersInside")]
        [Tooltip("Déclenché quand la condition n'est plus remplie.")]
        [SerializeField] private UnityEvent _onNotAllPlayersInside;

        [FormerlySerializedAs("onOccupancyChanged")] [SerializeField] private UnityEvent<int, int> _onOccupancyChanged;

        [FormerlySerializedAs("showDebugLogs")]
        [Header("Debug")]
        [SerializeField] private bool _showDebugLogs;
        [FormerlySerializedAs("drawGizmos")] [SerializeField] private bool _drawGizmos = true;

        [FormerlySerializedAs("gizmoWaitingColor")] [SerializeField] private Color _gizmoWaitingColor = new(0.1f, 0.9f, 1f, 0.9f);
        [FormerlySerializedAs("gizmoPendingColor")] [SerializeField] private Color _gizmoPendingColor = new(1f, 0.85f, 0.2f, 0.9f);
        [FormerlySerializedAs("gizmoReadyColor")] [SerializeField] private Color _gizmoReadyColor = new(0.2f, 1f, 0.25f, 0.9f);

        [SerializeField] private VolumeWeightInterpolator _volumeInterpolator;

        // Liste fournie par PlayerManager.
        private readonly List<Avatar> _activePlayers = new();

        // Avatars actuellement transportés par la cabine.
        private readonly HashSet<Avatar> _carriedPlayers = new();

        // CharacterControllers des Avatars transportés.
        // Le cache évite de rechercher le composant à chaque déplacement.
        private readonly Dictionary<Avatar, CharacterController> _carriedControllers = new();

        // Présence détectée directement par référence d'Avatar.
        private readonly HashSet<Avatar> _insidePlayers = new();

        // Empêche de réattacher un Avatar libéré à C tant qu'il n'a pas quitté le trigger.
        private readonly HashSet<Avatar> _releasedUntilExit = new();

        // Liste des Avatars réellement actifs et valides.
        private readonly List<Avatar> _validPlayers = new();

        private readonly HashSet<Avatar> _uniquePlayers = new();
        private readonly HashSet<Avatar> _processedPlayers = new();

        private float _activationTimer;

        private int _boolHash;
        private int _triggerHash;

        private bool _hasActivated;
        private bool _hasTriggeredOnce;
        private bool _hasBool;
        private bool _hasTrigger;
        private bool _hasPreviousCarryPosition;
        private bool _transportInProgress;

        private int _lastActiveCount = -1;
        private int _lastInsideCount = -1;

        private float _nextRefreshTime;
        private float _nextRepeatTime;

        // Position monde de la cabine à la frame précédente.
        private Vector3 _previousCarryPosition;

        public bool AllPlayersInside { get; private set; }
        public bool ActivationPending { get; private set; }

        public int ActivePlayerCount => _validPlayers.Count;
        public int InsidePlayerCount => _insidePlayers.Count;

        #region Unity Lifecycle

        private void Awake()
        {
            if (_triggerVolume == null)
                _triggerVolume = GetComponent<Collider>();

            if (_triggerVolume != null && !_triggerVolume.isTrigger)
            {
                UnityEngine.Debug.LogWarning(
                    $"[{nameof(AllPlayersTrigger)}] {name}: enabling Is Trigger on {_triggerVolume.name}.",
                    this);

                _triggerVolume.isTrigger = true;
            }

            if (_playerCarryTarget == null)
                _playerCarryTarget = transform;

            CacheAnimatorParameters();
        }

        private void Reset()
        {
            _triggerVolume = GetComponent<Collider>();

            if (_triggerVolume != null)
                _triggerVolume.isTrigger = true;
        }

        private void OnEnable()
        {
            AllPlayersInside = false;
            ActivationPending = false;
            _activationTimer = 0f;

            _hasActivated = false;
            _transportInProgress = false;
            _hasPreviousCarryPosition = false;

            _nextRefreshTime = 0f;
            _nextRepeatTime = 0f;

            _lastActiveCount = -1;
            _lastInsideCount = -1;

            _insidePlayers.Clear();
            _validPlayers.Clear();
            _uniquePlayers.Clear();

            RefreshOccupancy(true);
        }

        private void Update()
        {
            // 1) Détection périodique.
            if (_refreshInterval <= 0f || Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + _refreshInterval;
                RefreshOccupancy(false);
            }

            // 2) Compte à rebours du délai d'activation.
            if (ActivationPending)
            {
                _activationTimer -= _delayIgnoresTimeScale
                    ? Time.unscaledDeltaTime
                    : Time.deltaTime;

                if (_activationTimer <= 0f)
                {
                    ActivationPending = false;

                    // Re-vérification : la condition doit toujours être remplie.
                    if (AllPlayersInside)
                        Activate();
                }
            }

            // 3) Répétition optionnelle.
            // Elle ne commence qu'après une première activation effective.
            if (AllPlayersInside &&
                _hasActivated &&
                !ActivationPending &&
                _repeatWhileAllInside &&
                (!_triggerOnce || !_hasTriggeredOnce) &&
                Time.unscaledTime >= _nextRepeatTime)
            {
                _nextRepeatTime = Time.unscaledTime + _repeatInterval;
                InvokeReady();
            }
        }

        /// <summary>
        /// Récupère le déplacement monde exact de la cabine.
        /// Fonctionne avec les déplacements diagonaux.
        /// Le déplacement est mis en file sur Avatar puis consommé dans FixedUpdate,
        /// dans le même cycle physique que le FSM.
        /// </summary>
        private void LateUpdate()
        {
            if (!_transportInProgress ||
                _carriedPlayers.Count == 0 ||
                !_playerCarryTarget)
                return;

            Vector3 currentCarryPosition = _playerCarryTarget.position;

            if (!_hasPreviousCarryPosition)
            {
                _previousCarryPosition = currentCarryPosition;
                _hasPreviousCarryPosition = true;
                return;
            }

            // Déplacement réel de la cabine depuis la frame précédente.
            Vector3 cabinDisplacement = currentCarryPosition - _previousCarryPosition;

            if (cabinDisplacement.sqrMagnitude > 0.0000001f)
            {
                List<Avatar> invalidPlayers = null;

                foreach (Avatar player in _carriedPlayers)
                {
                    if (!player ||
                        !player.isActiveAndEnabled ||
                        !player.gameObject.activeInHierarchy ||
                        !_carriedControllers.TryGetValue(
                            player,
                            out CharacterController controller) ||
                        controller == null ||
                        !controller.enabled)
                    {
                        invalidPlayers ??= new List<Avatar>();
                        invalidPlayers.Add(player);
                        continue;
                    }

                    // Queue le déplacement de plateforme : Avatar le consommera
                    // au prochain FixedUpdate, avant son déplacement FSM normal.
                    player.QueueExternalMovement(cabinDisplacement);
                }

                if (invalidPlayers != null)
                {
                    for (int i = 0; i < invalidPlayers.Count; i++)
                        StopCarryingPlayer(invalidPlayers[i], true);
                }
            }

            // Mise à jour de la position de référence.
            _previousCarryPosition = currentCarryPosition;
        }

        private void OnDisable()
        {
            // Sécurité : on libère systématiquement tous les Avatars.
            ReleaseAllCarriedPlayers();

            _releasedUntilExit.Clear();
            _insidePlayers.Clear();
            _validPlayers.Clear();
            _uniquePlayers.Clear();

            ActivationPending = false;
            _hasActivated = false;
            _transportInProgress = false;
            _hasPreviousCarryPosition = false;

            if (_targetAnimator != null && _hasBool)
                _targetAnimator.SetBool(_boolHash, false);
        }

        private void OnDrawGizmos()
        {
            if (!_drawGizmos)
                return;

            Collider volume =
                _triggerVolume != null ? _triggerVolume : GetComponent<Collider>();

            if (volume == null)
                return;

            Gizmos.color = ActivationPending
                ? _gizmoPendingColor
                : AllPlayersInside
                    ? _gizmoReadyColor
                    : _gizmoWaitingColor;

            if (volume is BoxCollider box)
            {
                Matrix4x4 previous = Gizmos.matrix;

                Gizmos.matrix = box.transform.localToWorldMatrix;
                Gizmos.DrawWireCube(box.center, box.size);

                Gizmos.matrix = previous;
            }
            else if (volume is SphereCollider sphere)
            {
                Matrix4x4 previous = Gizmos.matrix;

                Gizmos.matrix = sphere.transform.localToWorldMatrix;
                Gizmos.DrawWireSphere(sphere.center, sphere.radius);

                Gizmos.matrix = previous;
            }
            else
            {
                Gizmos.DrawWireCube(volume.bounds.center, volume.bounds.size);
            }
        }

        private void OnValidate()
        {
            if (_triggerVolume == null)
                _triggerVolume = GetComponent<Collider>();

            _refreshInterval = Mathf.Max(0f, _refreshInterval);
            _boundsTolerance = Mathf.Max(0f, _boundsTolerance);
            _activationDelay = Mathf.Max(0f, _activationDelay);
            _repeatInterval = Mathf.Max(0.05f, _repeatInterval);

            CacheAnimatorParameters();
        }

        #endregion

        public void ForceRefresh()
        {
            RefreshOccupancy(false);
        }

        #region Detection

        /// <summary>
        /// Actualise la liste des Avatars actifs et leur présence dans le trigger.
        /// </summary>
        private void RefreshOccupancy(bool forceEvents)
        {
            if (_playerManager == null || _triggerVolume == null)
            {
                if (_showDebugLogs)
                {
                    UnityEngine.Debug.LogWarning(
                        $"[{nameof(AllPlayersTrigger)}] {name}: assign PlayerManager and Trigger Collider.",
                        this);
                }

                ReleaseAllCarriedPlayers();

                _insidePlayers.Clear();
                _validPlayers.Clear();
                _activePlayers.Clear();
                _uniquePlayers.Clear();

                SetReady(false, forceEvents);
                return;
            }

            _activePlayers.Clear();
            _validPlayers.Clear();
            _insidePlayers.Clear();
            _uniquePlayers.Clear();

            _playerManager.GetActivePlayers(_activePlayers);

            // Déduplication : un Avatar ne doit jamais être compté deux fois.
            for (int i = 0; i < _activePlayers.Count; i++)
            {
                Avatar player = _activePlayers[i];

                if (player == null ||
                    !player.isActiveAndEnabled ||
                    !player.gameObject.activeInHierarchy)
                    continue;

                if (!_uniquePlayers.Add(player))
                    continue;

                _validPlayers.Add(player);

                bool isInside = IsPlayerInsideTrigger(player);

                if (isInside)
                {
                    _insidePlayers.Add(player);
                }
                else
                {
                    // Pendant le trajet, le transport reste attaché aux Avatars
                    // présents au départ. Le trigger peut temporairement se décaler
                    // d'un tick physique pendant que le déplacement est mis en file.
                    if (!_transportInProgress)
                    {
                        // Une sortie autorise un prochain transport.
                        _releasedUntilExit.Remove(player);
                        StopCarryingPlayer(player);
                    }
                }
            }

            // Avatars retirés/désactivés pendant qu'ils étaient transportés : on les libère.
            List<Avatar> stalePlayers = null;

            foreach (Avatar player in _carriedPlayers)
            {
                if (player == null || !_uniquePlayers.Contains(player))
                {
                    stalePlayers ??= new List<Avatar>();
                    stalePlayers.Add(player);
                }
            }

            if (stalePlayers != null)
            {
                for (int i = 0; i < stalePlayers.Count; i++)
                    StopCarryingPlayer(stalePlayers[i], true);
            }

            int total = _validPlayers.Count;
            int inside = _insidePlayers.Count;

            if (total != _lastActiveCount || inside != _lastInsideCount)
            {
                _onOccupancyChanged?.Invoke(inside, total);

                if (_showDebugLogs)
                {
                    UnityEngine.Debug.Log(
                        $"[{nameof(AllPlayersTrigger)}] {name}: {inside}/{total} active Avatars inside (mode: {_detectionMode}).",
                        this);
                }

                _lastActiveCount = total;
                _lastInsideCount = inside;
            }

            SetReady(IsActivationConditionMet(total, inside), forceEvents);
        }

        /// <summary>
        /// Détermine si un Avatar est physiquement présent dans le volume.
        /// Si un Detection Point Override est assigné, il est prioritaire.
        /// Sinon, les colliders actifs du personnage sont utilisés.
        /// </summary>
        private bool IsPlayerInsideTrigger(Avatar player)
        {
            if (player == null || _triggerVolume == null)
                return false;

            // Mode personnalisé : test d'un point précis de l'Avatar.
            if (_detectionPointOverride != null)
            {
                Vector3 point = player.transform.TransformPoint(
                    _detectionPointOverride.localPosition);

                Vector3 closest = _triggerVolume.ClosestPoint(point);

                return (closest - point).sqrMagnitude <=
                       _boundsTolerance * _boundsTolerance;
            }

            Collider[] playerColliders =
                player.GetComponentsInChildren<Collider>(false);

            bool hasUsableCollider = false;

            for (int i = 0; i < playerColliders.Length; i++)
            {
                Collider playerCollider = playerColliders[i];

                if (playerCollider == null ||
                    !playerCollider.enabled ||
                    !playerCollider.gameObject.activeInHierarchy ||
                    playerCollider == _triggerVolume ||
                    playerCollider.isTrigger)
                    continue;

                hasUsableCollider = true;

                // Premier filtre rapide : les volumes englobants doivent se croiser.
                if (!_triggerVolume.bounds.Intersects(playerCollider.bounds))
                    continue;

                // Test géométrique précis.
                bool penetrationDetected = Physics.ComputePenetration(
                    _triggerVolume,
                    _triggerVolume.transform.position,
                    _triggerVolume.transform.rotation,
                    playerCollider,
                    playerCollider.transform.position,
                    playerCollider.transform.rotation,
                    out _,
                    out _);

                if (penetrationDetected)
                    return true;

                // Tolérance pour les contacts très proches.
                Bounds bounds = playerCollider.bounds;

                Vector3[] samplePoints =
                {
                    bounds.center,
                    bounds.min,
                    bounds.max,
                    new(bounds.min.x, bounds.min.y, bounds.max.z),
                    new(bounds.min.x, bounds.max.y, bounds.min.z),
                    new(bounds.max.x, bounds.min.y, bounds.min.z),
                    new(bounds.max.x, bounds.max.y, bounds.min.z),
                    new(bounds.min.x, bounds.max.y, bounds.max.z),
                    new(bounds.max.x, bounds.min.y, bounds.max.z)
                };

                for (int p = 0; p < samplePoints.Length; p++)
                {
                    Vector3 point = samplePoints[p];
                    Vector3 closest = _triggerVolume.ClosestPoint(point);

                    if ((closest - point).sqrMagnitude <=
                        _boundsTolerance * _boundsTolerance)
                        return true;
                }
            }

            // Fallback si l'Avatar ne possède aucun collider exploitable.
            if (!hasUsableCollider)
            {
                Vector3 point = player.transform.position;
                Vector3 closest = _triggerVolume.ClosestPoint(point);

                return (closest - point).sqrMagnitude <=
                       _boundsTolerance * _boundsTolerance;
            }

            return false;
        }

        /// <summary>
        /// Évalue la condition d'activation selon le mode choisi dans l'Inspector.
        /// </summary>
        private bool IsActivationConditionMet(int total, int inside)
        {
            if (total <= 0 || inside <= 0)
                return false;

            switch (_detectionMode)
            {
                case DetectionMode.FirstPlayerEnters:
                    return /* inside >= 1; */ true; // TODO: Expression always true ?

                case DetectionMode.AllPlayersInside:
                default:
                    return inside >= total;
            }
        }

        /// <summary>
        /// Met à jour l'état de disponibilité du trigger.
        /// </summary>
        private void SetReady(bool ready, bool forceEvents)
        {
            bool changed = AllPlayersInside != ready;
            AllPlayersInside = ready;

            if (_targetAnimator != null && _hasBool)
                _targetAnimator.SetBool(_boolHash, ready);

            if (ready)
            {
                // Une activation unique déjà consommée ne doit jamais repartir,
                // même après une sortie du trigger ou une réactivation du composant.
                if (_triggerOnce && _hasTriggeredOnce)
                {
                    ActivationPending = false;
                    _activationTimer = 0f;
                    return;
                }

                // Ne jamais redémarrer un délai simplement parce qu'un refresh
                // ou un ForceRefresh a été exécuté.
                if (!changed)
                    return;

                if (_activationDelay <= 0f)
                {
                    Activate();
                }
                else
                {
                    ActivationPending = true;
                    _activationTimer = _activationDelay;

                    if (_showDebugLogs)
                    {
                        UnityEngine.Debug.Log(
                            $"[{nameof(AllPlayersTrigger)}] {name}: activation dans {_activationDelay:F2}s.",
                            this);
                    }
                }

                return;
            }

            // La condition n'est plus remplie : annulation du délai.
            ActivationPending = false;
            _activationTimer = 0f;
            _hasActivated = false;

            if (changed || forceEvents)
                _onNotAllPlayersInside?.Invoke();
        }

        private void Activate()
        {
            if (!AllPlayersInside || (_triggerOnce && _hasTriggeredOnce))
                return;

            ActivationPending = false;
            _hasActivated = true;

            if (_triggerOnce)
                _hasTriggeredOnce = true;
            _nextRepeatTime = Time.unscaledTime + _repeatInterval;

            InvokeReady();
        }

        private void InvokeReady()
        {
            if (_targetAnimator != null && _hasTrigger)
                _targetAnimator.SetTrigger(_triggerHash);

            _onAllPlayersInside?.Invoke();

            if (_showDebugLogs)
            {
                UnityEngine.Debug.Log(
                    $"[{nameof(AllPlayersTrigger)}] {name}: condition '{_detectionMode}' remplie, animation déclenchée.",
                    this);
            }
        }

        #endregion

        #region Movement Space

        /// <summary>
        /// Animation Event.
        ///
        /// Assigne aux Avatars actifs le Movement Space correspondant à l'index reçu.
        /// Configurer le paramètre Int de l'Animation Event (index commençant à 0).
        ///
        /// L'Avatar reste propriétaire de son MovementSpace.
        /// SetStartingMovementSpace effectue le transfert d'inscription :
        /// - désinscription de l'ancien MovementSpace ;
        /// - mise à jour de l'Avatar ;
        /// - inscription dans le nouveau MovementSpace.
        ///
        /// Les transitions géométriques restent entièrement gérées par MovementSpace.
        /// </summary>
        public void SetMovementSpaceForAllPlayers(int movementSpaceIndex)
        {
            if (_playerManager == null)
            {
                UnityEngine.Debug.LogError(
                    $"[{nameof(AllPlayersTrigger)}] {name}: PlayerManager is missing.",
                    this);
                return;
            }

            if (_movementSpaces == null ||
                movementSpaceIndex < 0 ||
                movementSpaceIndex >= _movementSpaces.Length)
            {
                UnityEngine.Debug.LogError(
                    $"[{nameof(AllPlayersTrigger)}] {name}: Movement Space index " +
                    $"{movementSpaceIndex} is invalid. Configure the Movement Spaces array " +
                    "and use a valid Animation Event Int parameter.",
                    this);
                return;
            }

            MovementSpace targetMovementSpace = _movementSpaces[movementSpaceIndex];

            if (targetMovementSpace == null)
            {
                UnityEngine.Debug.LogError(
                    $"[{nameof(AllPlayersTrigger)}] {name}: Movement Space at index " +
                    $"{movementSpaceIndex} is not assigned.",
                    this);
                return;
            }

            _activePlayers.Clear();
            _processedPlayers.Clear();

            _playerManager.GetActivePlayers(_activePlayers);

            int assignedCount = 0;

            for (int i = 0; i < _activePlayers.Count; i++)
            {
                Avatar player = _activePlayers[i];

                if (player == null ||
                    !player.isActiveAndEnabled ||
                    !player.gameObject.activeInHierarchy)
                    continue;

                if (!_processedPlayers.Add(player))
                    continue;

                // API actuelle de l'Avatar.
                // Ne pas appeler directement MovementSpace.RegisterPlayer :
                // Avatar doit d'abord libérer son ancien propriétaire.
                player.SetStartingMovementSpace(targetMovementSpace);

                // Vérification du transfert effectif.
                if (player.CurrentMovementSpace == targetMovementSpace)
                    assignedCount++;
                else if (_showDebugLogs)
                {
                    UnityEngine.Debug.LogWarning(
                        $"[{nameof(AllPlayersTrigger)}] {player.name}: transfert vers " +
                        $"'{targetMovementSpace.name}' non confirmé.",
                        player);
                }
            }

            if (_showDebugLogs)
            {
                UnityEngine.Debug.Log(
                    $"[{nameof(AllPlayersTrigger)}] {name}: Movement Space " +
                    $"'{targetMovementSpace.name}' (index {movementSpaceIndex}) assigned to " +
                    $"{assignedCount} Avatar(s).",
                    this);
            }
        }

        #endregion

        #region Carry (Character Controller)

        /// <summary>
        /// Appelé par un Animation Event au point B.
        /// Commence à transporter les Avatars présents avec le mouvement de la cabine.
        /// </summary>
        public void BeginElevatorTransport()
        {
            if (!_carryPlayersWhileInside || _transportInProgress)
                return;

            if (_playerCarryTarget == null)
            {
                UnityEngine.Debug.LogError(
                    $"[{nameof(AllPlayersTrigger)}] {name}: impossible de démarrer le transport, Player Carry Target manquant.",
                    this);

                return;
            }

            // Actualise la liste avant de prendre la décision.
            RefreshOccupancy(false);

            if (!AllPlayersInside)
            {
                if (_showDebugLogs)
                {
                    UnityEngine.Debug.LogWarning(
                        $"[{nameof(AllPlayersTrigger)}] {name}: transport annulé, la condition du Detection Mode n'est plus remplie.",
                        this);
                }

                return;
            }

            _transportInProgress = true;
            _previousCarryPosition = _playerCarryTarget.position;
            _hasPreviousCarryPosition = true;

            int attachedCount = 0;
            bool failed = false;

            for (int i = 0; i < _validPlayers.Count; i++)
            {
                Avatar player = _validPlayers[i];

                if (player == null ||
                    !player.isActiveAndEnabled ||
                    !player.gameObject.activeInHierarchy)
                    continue;

                if (!_insidePlayers.Contains(player))
                    continue;

                // Un Avatar libéré à l'arrivée précédente doit sortir du trigger
                // avant de pouvoir être transporté à nouveau.
                if (_releasedUntilExit.Contains(player))
                    continue;

                if (!CarryPlayerIfNeeded(player))
                {
                    failed = true;
                    break;
                }

                attachedCount++;
            }

            if (failed)
            {
                ReleaseAllCarriedPlayers();

                _transportInProgress = false;
                _hasPreviousCarryPosition = false;

                UnityEngine.Debug.LogError(
                    $"[{nameof(AllPlayersTrigger)}] {name}: transport annulé, impossible de transporter tous les Avatars.",
                    this);

                return;
            }

            if (_showDebugLogs)
            {
                UnityEngine.Debug.Log(
                    $"[{nameof(AllPlayersTrigger)}] {name}: transport démarré avec {attachedCount} Avatar(s).",
                    this);
            }
        }

        /// <summary>
        /// Enregistre un Avatar pour le transporter avec la cabine.
        /// </summary>
        private bool CarryPlayerIfNeeded(Avatar player)
        {
            if (!_carryPlayersWhileInside || player == null)
                return false;

            if (_carriedPlayers.Contains(player))
                return true;

            CharacterController controller =
                player.GetComponent<CharacterController>();

            if (controller == null || !controller.enabled)
            {
                UnityEngine.Debug.LogError(
                    $"[{nameof(AllPlayersTrigger)}] {player.name}: CharacterController manquant ou désactivé.",
                    player);

                return false;
            }

            _carriedPlayers.Add(player);
            _carriedControllers[player] = controller;

            if (_showDebugLogs)
            {
                UnityEngine.Debug.Log(
                    $"[{nameof(AllPlayersTrigger)}] {player.name} transporté avec la cabine via CharacterController.",
                    player);
            }

            return true;
        }

        /// <summary>
        /// Arrête le transport d'un Avatar.
        /// </summary>
        private void StopCarryingPlayer(Avatar player, bool force = false)
        {
            if (!force && !_stopCarryingOnExit)
                return;

            if (ReferenceEquals(player, null))
                return;

            if (!_carriedPlayers.Remove(player))
                return;

            _carriedControllers.Remove(player);

            if (_showDebugLogs && player != null)
            {
                UnityEngine.Debug.Log(
                    $"[{nameof(AllPlayersTrigger)}] {player.name} libéré de la cabine.",
                    this);
            }
        }

        /// <summary>
        /// Libère tous les Avatars actuellement transportés.
        /// </summary>
        private void ReleaseAllCarriedPlayers()
        {
            if (_carriedPlayers.Count == 0)
            {
                _carriedControllers.Clear();
                return;
            }

            _carriedPlayers.Clear();
            _carriedControllers.Clear();
        }

        /// <summary>
        /// Appelé par un Animation Event au point C.
        /// Arrête le transport et empêche un nouveau transport avant la sortie du trigger.
        /// </summary>
        public void ReleaseAllCarriedPlayersAtDestination()
        {
            foreach (Avatar player in _carriedPlayers)
            {
                if (player != null)
                    _releasedUntilExit.Add(player);
            }

            ReleaseAllCarriedPlayers();

            _transportInProgress = false;
            _hasPreviousCarryPosition = false;

            if (_showDebugLogs)
            {
                UnityEngine.Debug.Log(
                    $"[{nameof(AllPlayersTrigger)}] {name}: arrivée, tous les Avatars ont été libérés.",
                    this);
            }
        }

        #endregion

        #region Misc

        private void CacheAnimatorParameters()
        {
            _hasTrigger =
                _targetAnimator != null &&
                !string.IsNullOrWhiteSpace(_animatorTriggerName);

            _hasBool =
                _targetAnimator != null &&
                !string.IsNullOrWhiteSpace(_animatorBoolName);

            if (_hasTrigger)
                _triggerHash = Animator.StringToHash(_animatorTriggerName);

            if (_hasBool)
                _boolHash = Animator.StringToHash(_animatorBoolName);
        }

        public void InterpolatePpVolumes()
        {
            if (_volumeInterpolator != null)
                _volumeInterpolator.TransitionToB();
        }

        #endregion
    }
}