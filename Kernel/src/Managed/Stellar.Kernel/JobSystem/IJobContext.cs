using System.Threading;

using Stellar.Kernel.Data.Context;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// What an <see cref="IJob"/> gets while it runs: itself, and a token that asks it to stop early.
/// </summary>
/// <remarks>
/// <para>Each run of <see cref="IJob.Execute"/> gets a context; its <see cref="IContext.Sender"/> is the scheduler.</para>
/// <para>The token is cancelled by a reset of the scheduler, or by a pool stopped without waiting.</para>
/// </remarks>
public interface IJobContext
    : IContext
{
    /// <summary>
    /// Gets the job that runs.
    /// </summary>
    IJob Job { get; }

    /// <summary>
    /// Gets a token that asks the job to stop early.
    /// </summary>
    /// <remarks>
    /// Check <see cref="CancellationToken.IsCancellationRequested"/> now and then in a long job, and return when it is
    /// set.
    /// </remarks>
    CancellationToken CancellationToken { get; }
}
