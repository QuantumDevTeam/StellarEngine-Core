using Stellar.Kernel.JobSystem;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// One thing a stage waits for: a job or a task.
/// </summary>
/// <param name="Job">The job, or <c>null</c>.</param>
/// <param name="Task">The task, or <c>null</c>.</param>
internal readonly record struct StageWait(IJob? Job, Task? Task);
