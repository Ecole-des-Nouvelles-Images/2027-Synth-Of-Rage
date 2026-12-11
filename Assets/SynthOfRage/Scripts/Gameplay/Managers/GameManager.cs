using System.Collections.Generic;
using UnityEngine;
using SynthOfRage.Scripts.Utilities;

namespace SynthOfRage.Scripts.Gameplay.Managers
{
    /// <summary>
    /// Mostly responsible for managing the game-loop and oversee the whole game execution.<br/>
    /// Might as well be kept through the game lifecycle.
    /// <seealso cref="Object.DontDestroyOnLoad"/>
    /// </summary>
    public class GameManager: SingletonMonoBehaviour<GameManager>
    {
        public List<GameObject> PlayerList;
    }
}