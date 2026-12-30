namespace Stellar.Kernel.Lifecycle;

/// <summary>
/// The usual orders of the participants of a pipeline: lower runs first (<see cref="IPipeline.Add"/>). Any other number does
/// too, such as <c>ParticipantOrder.Engine + 10</c>.
/// </summary>
/// <example>
/// <code>
/// // In the entry point of a module
/// context.Engine!.MainPipeline.Add(this, order: ParticipantOrder.Engine);
/// </code>
/// </example>
public static class ParticipantOrder
{
    /// <summary>
    /// The modules of the engine: before the application.
    /// </summary>
    public const int Engine = -1000;

    /// <summary>
    /// The application, and whoever is added without an order.
    /// </summary>
    public const int Application = 0;
}
