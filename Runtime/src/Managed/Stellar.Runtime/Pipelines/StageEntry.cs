namespace Stellar.Runtime.Pipelines;
// #<WIP>
/// <summary>
/// One participant in the list of a stage.
/// </summary>
/// <param name="participant">Whom to call.</param>
/// <param name="call">What to call; <c>null</c> in the stage of the fixed steps, which have a context of their own.</param>
internal readonly struct StageEntry(Participant participant, StageCall? call)
{
    /// <summary>The participant.</summary>
    public readonly Participant Participant = participant;

    /// <summary>Its method.</summary>
    public readonly StageCall? Call = call;
}
