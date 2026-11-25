using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.Avatar
{
    /// <summary>
    /// The main class that represents the player.
    /// Act as a hub or context for all other required components and gameplay logic
    /// </summary>
    [RequireComponent(typeof(AvatarController))]
    public class Avatar : UnitBase
    {
        protected override void Awake()
        {
            base.Awake();
        }

        protected override void Update()
        {
            base.Update();
        }
    }
}
