using System;
using System.Collections.Generic;
using NUnit.Framework;
using SynthOfRage.Scripts.Gameplay.Common;
using SynthOfRage.Scripts.Gameplay.Common.GameState;
using SynthOfRage.Scripts.Utilities;

namespace SynthOfRage.Scripts.Gameplay.Managers
{
    /// <summary>
    /// Mostly responsible for managing the game-loop and oversee the whole game execution.<br/>
    /// Might as well be kept through the game lifecycle.
    /// <seealso cref="UnityEngine.Object.DontDestroyOnLoad"/>
    /// </summary>
    public class GameManager: SingletonMonoBehaviour<GameManager>
    {
        private List<GameState> _gameStates;
        private GameState _currentGameState;
        
        private void Start()
        {
            DontDestroyOnLoad(gameObject);
            _gameStates.Add(new TitleScreenState());
            _currentGameState = _gameStates[0];
            _currentGameState.Start();
        }

        private void Update()
        {
            _currentGameState.Update();
        }
        
        private void SwitchState(GameState state) {_currentGameState = state;}
    }
}