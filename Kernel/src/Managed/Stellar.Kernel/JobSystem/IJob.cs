using System.Collections.Generic;

using Stellar.Kernel.Lifecycle;
using Stellar.Kernel.Quantization;

namespace Stellar.Kernel.JobSystem;

/// <summary>
/// A unit of work over the parts [0, <see cref="Count"/>), scheduled and run by an <see cref="IJobScheduler"/>.
/// </summary>
/// <remarks>
/// <para>The system calls <see cref="Execute"/> with pieces of at most <see cref="Grain"/> parts, maybe on several
/// threads at once. A single job has one part: one call, with the piece [0, 1).</para>
/// <para>The job runs once every job of <see cref="Dependencies"/> has completed; if one fails or is cancelled, this
/// one is cancelled and its state tells why (<see cref="JobState"/>). The identifier (<see cref="IIdentifiableQuantumObject.UID"/>)
/// is the key other jobs depend on.</para>
/// <para>Mirrors IJob of the native kernel (JobSystem/Contracts/Job/Interfaces.h).</para>
/// </remarks>
public interface IJob
    : IIdentifiableQuantumObject
{
    /// <summary>
    /// Gets the priority: higher runs first among ready jobs, whenever it was scheduled.
    /// </summary>
    int Priority { get; }

    /// <summary>
    /// Gets the identifiers of the jobs that must complete before this one runs. May be empty.
    /// </summary>
    /// <remarks>Dependencies are jobs given before this one, so the graph has no cycles.</remarks>
    IReadOnlyList<Identifier> Dependencies { get; }

    /// <summary>
    /// Gets the number of parts: 1 for a single job, 0 completes the job without a call.
    /// </summary>
    int Count { get; }

    /// <summary>
    /// Gets the parts one call runs at most; at least 1. Big enough that a piece is worth handing to a thread.
    /// </summary>
    int Grain { get; }

    /// <summary>
    /// Gets by when a frame needs the job: <see cref="IEngineInstance.MainPipeline"/> waits for it before that stage.
    /// <see cref="JobDeadline.Default"/> takes the deadline of the job system.
    /// </summary>
    JobDeadline Deadline => JobDeadline.Default;

    /// <summary>
    /// Runs the parts [<paramref name="begin"/>, <paramref name="end"/>).
    /// </summary>
    /// <param name="context">What the job gets while it runs.</param>
    /// <param name="begin">The first part of the piece.</param>
    /// <param name="end">The part after the last one of the piece.</param>
    /// <remarks>
    /// <para>Pieces of one job may run at once on several threads: touch only what belongs to the parts, or lock.</para>
    /// <para>An exception fails the whole job: the pieces not started yet are skipped.</para>
    /// </remarks>
    void Execute(IJobContext context, int begin, int end);
}
