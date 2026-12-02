using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Interfaces
{

    /// <summary>
    /// Contract that provide inheritors the functionality to be interacted with by the players.
    /// </summary>
    public interface IInteractable
    {
        public void Interact();
    }
}
