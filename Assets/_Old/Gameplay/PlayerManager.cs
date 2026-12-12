using System.Collections.Generic;
using SynthOfRage.Scripts.Gameplay.Unit.Player;
using UnityEngine;
using Avatar = SynthOfRage.Scripts.Gameplay.Unit.Player.Avatar;

namespace _Old.Gameplay
{
    public class PlayerManager : MonoBehaviour
    {
        [Header("Players")]
        [Tooltip("Liste de tous les Avatars de la scène. Un Avatar désactivé est automatiquement ignoré.")]
        [SerializeField] private List<Avatar> players = new();

        private readonly List<Avatar> activePlayers = new();

        public IReadOnlyList<Avatar> Players => players;

        public int ActivePlayerCount
        {
            get
            {
                RefreshActivePlayers();
                return activePlayers.Count;
            }
        }

        /// <summary>
        /// Rebuilds the active player list.
        /// An Avatar is active only if its GameObject is active in the hierarchy
        /// and its component is enabled.
        /// </summary>
        public void RefreshActivePlayers()
        {
            activePlayers.Clear();

            if (players == null)
                return;

            foreach (Avatar player in players)
            {
                if (player == null)
                    continue;

                if (!player.gameObject.activeInHierarchy || !player.enabled)
                    continue;

                if (!activePlayers.Contains(player))
                    activePlayers.Add(player);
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
            results.AddRange(activePlayers);
        }

        /// <summary>
        /// Returns the active Avatar at the requested index.
        /// </summary>
        public Avatar GetActivePlayer(int index)
        {
            RefreshActivePlayers();

            if (index < 0 || index >= activePlayers.Count)
                return null;

            return activePlayers[index];
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (players == null)
                players = new List<Avatar>();

            // Remove null references and duplicate entries.
            HashSet<Avatar> uniquePlayers = new();

            for (int i = players.Count - 1; i >= 0; i--)
            {
                Avatar player = players[i];

                if (player == null || !uniquePlayers.Add(player))
                    players.RemoveAt(i);
            }
        }
#endif
    }
}