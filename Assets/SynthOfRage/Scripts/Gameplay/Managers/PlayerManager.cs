using System;
using System.Collections.Generic;
using NUnit.Framework;
using SynthOfRage.Scripts.Gameplay.Common;
using SynthOfRage.Scripts.Utilities;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Managers
{
    public class PlayerManager: SingletonMonoBehaviour<PlayerManager>
    {
        private List<GameObject> _players;
        public List<GameObject> Players => _players;

        private int _maxPlayersCommonLife;
        public int MaxPlayersCommonLife => _maxPlayersCommonLife;
        
        private int _currentPlayersCommonLife;
        public int CurrentPlayersCommonLife => _currentPlayersCommonLife;

        private void OnEnable()
        {
            GameplayEvents.OnPlayerDeath += DecreaseCommonLife;
        }

        private void OnDisable()
        {
            GameplayEvents.OnPlayerDeath -= DecreaseCommonLife;
        }

        private void DecreaseCommonLife()
        {
            _currentPlayersCommonLife -= 1;
            if (_maxPlayersCommonLife <= 0)GameplayEvents.OnGameOver?.Invoke();
        }
    }
}