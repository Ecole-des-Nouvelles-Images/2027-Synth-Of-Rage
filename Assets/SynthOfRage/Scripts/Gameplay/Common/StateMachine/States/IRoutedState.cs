namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine.States
{
    /// <summary>
    /// Contract that lets inheritors route a command "payload" to a concrete variant state:
    /// <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.OutputStateID"/> (set when <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.HasMultipleOutputs"/> is true — typically
    /// pushed by foe/boss AI) selects the target through the route table (read by <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.ResolveCommand"/>).
    /// </summary>
    public interface IRoutedState
    {
        /// <summary>
        /// Resolves the command payload into the concrete state to run: looks <paramref name="outputId"/> up in the
        /// state's route table and returns the matching live state instance. Called by <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.ResolveCommand"/>
        /// when <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.HasMultipleOutputs"/> is true.
        /// </summary>
        /// <param name="outputId">The payload carried by the incoming <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand"/>.</param>
        /// <returns>The state instance to run, or the routed state itself as fallback.</returns>
        BaseState ResolveOutput(int outputId);
    }
}
