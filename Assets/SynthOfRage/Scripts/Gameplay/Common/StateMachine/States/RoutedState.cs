using SynthOfRage.Scripts.Gameplay.Common.Data;
using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine.States
{
    /// <summary>
    /// A chainable state that additionally resolves command payloads (<see cref="InputCommand.OutputStateID"/>):
    /// the <see cref="RouteTable"/> on its <see cref="StateSO"/> maps an output id to a variant state asset,
    /// which is then resolved to a live state instance. An unknown or absent id falls back to this root
    /// state itself. Used e.g. by boss "root" attack states with several patterns behind one command.
    /// </summary>
    [Preserve]
    public class RoutedState : ChainableState, IRoutedState
    {
        public RoutedState(FSM context) : base(context) { }

        /// <inheritdoc />
        public virtual BaseState ResolveOutput(int outputId)
        {
            if (StateData is IRoutable { Route: not null } routable)
            {
                StateSO variant = routable.Route.Resolve(outputId);
                if (variant && Context.States.TryGetByData(variant, out BaseState target))
                    return target;
            }

            return this;
        }
    }
}
