namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine.States
{
    /// <summary>
    /// Contract that lets inheritors route a command "payload" to a concrete variant state:
    /// <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.OutputStateID">InputCommand.OutputStateID</see>
    ///  selects the target through the route table (read by <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.ResolveCommand">UnitBase.ResolveCommand</see>).
    /// </summary>
    /// <remarks>Set when <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.HasMultipleOutputs">InputCommand.HasMultipleOutputs</see> is true.<br/>
    /// Typically pushed by foe/boss AI</remarks>
    public interface IRoutedState
    {
        /// <summary>
        /// Resolves the command payload into the concrete state to run.<br/>
        /// Looks <paramref name="outputId"/> up in the state's route table and returns the matching live state instance.<br/>
        /// </summary>
        /// <param name="outputId">The payload carried by the incoming <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand"/>.</param>
        /// <returns>The state instance to run, or the routed state itself as fallback.</returns>
        /// <remarks> Called by <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.ResolveCommand">UnitBase.ResolveCommand</see>
        /// when <see cref="SynthOfRage.Scripts.Gameplay.Common.InputCommands.InputCommand.HasMultipleOutputs">InputCommand.HasMultipleOutputs</see> is true.</remarks>
        BaseState ResolveOutput(int outputId);
    }
}
