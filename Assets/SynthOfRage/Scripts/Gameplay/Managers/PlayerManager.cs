using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;

namespace SynthOfRage.Scripts.Gameplay.Managers
{
    public class PlayerManager : MonoBehaviour
    {
        [FormerlySerializedAs("players")]
        [Header("Players")]
        [Tooltip("Liste de tous les Avatars de la scène. Un Avatar désactivé est automatiquement ignoré.")]
        [SerializeField] private List<Avatar> _players = new();

        private readonly List<Avatar> _activePlayers = new();

        public IReadOnlyList<Avatar> Players => _players;

        public int ActivePlayerCount
        {
            get
            {
                RefreshActivePlayers();
                return _activePlayers.Count;
            }
        }

        /// <summary>
        /// Rebuilds the active player list.
        /// An Avatar is active only if its GameObject is active in the hierarchy
        /// and its component is enabled.
        /// </summary>
        public void RefreshActivePlayers()
        {
            _activePlayers.Clear();

            if (_players == null)
                return;

            foreach (Avatar player in _players)
            {
                if (player == null)
                    continue;

                if (!player.gameObject.activeInHierarchy || !player.enabled)
                    continue;

                if (!_activePlayers.Contains(player))
                    _activePlayers.Add(player);
            }
        }

        /// <summary>
        /// Copies active players into an external reusable list.
        /// </summary>
        public void GetActivePlayers(List<Avatar> results)
        {
            if (results == null)
                return;

            RefreshActivePlayers();

            results.Clear();
            results.AddRange(_activePlayers);
        }

        /// <summary>
        /// Returns the active Avatar at the requested index.
        /// </summary>
        public Avatar GetActivePlayer(int index)
        {
            RefreshActivePlayers();

            if (index < 0 || index >= _activePlayers.Count)
                return null;

            return _activePlayers[index];
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_players == null)
                _players = new List<Avatar>();

            // Remove null references and duplicate entries.
            HashSet<Avatar> uniquePlayers = new();

            for (int i = _players.Count - 1; i >= 0; i--)
            {
                Avatar player = _players[i];

                if (player == null || !uniquePlayers.Add(player))
                    _players.RemoveAt(i);
            }
        }
#endif
    }
}
