// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Types.h
/// @brief Forward declarations for the public job system contract surface.
///
/// The header is definition-free, as Platform/Types.h: the interfaces refer to each other (a job to its context, the
/// pool to its queue) without pulling in the complete contract headers. Include Kernel/jobs_contracts.h when
/// definitions are required.
///
/// The contracts mirror the managed ones (Stellar.Kernel.JobSystem) and sit on the C ABI of JobSystem/Abi.h: a module
/// implements them in C++, and both wrappers of the module (C++/CLI and P/Invoke) show them to C#.
#pragma once

/// @brief Job system contracts: jobs, their state, the ready queue, the scheduler and the worker threads.
///
/// The state of a job (Contracts/Core) is in the namespace itself; each folder of Contracts has a namespace of its own.
namespace Stellar::Native::Kernel::JobSystem
{
    /// @brief Where a job is. The values are the STELLAR_JOB_STATUS_* of the ABI.
    enum class API JobStatus : int32_t;

    /// @brief Why a job was cancelled: flags, the STELLAR_JOB_CANCEL_REASON_* of the ABI.
    enum class API JobCancelReasons : uint32_t;

    /// @brief The state of a job: live, or what it ended with.
    struct JobState;

    /// @brief A job and what it gets while it runs.
    namespace Job
    {
        /// @brief A unit of work over a range of parts, run once its dependencies have completed.
        class API IJob;

        /// @brief What a job gets while it runs.
        class API IJobContext;
    }

    /// @brief The ready queue.
    namespace Queue
    {
        /// @brief Jobs whose dependencies have completed, highest priority first.
        class API IJobQueue;
    }

    /// @brief The planner of jobs.
    namespace Scheduler
    {
        /// @brief Plans jobs by their dependencies and hands the ready ones to the threads.
        class API IJobScheduler;
    }

    /// @brief The job system as a whole.
    namespace System
    {
        /// @brief The planner, the ready queue and the worker threads of an engine, as one service.
        class API IJobSystem;
    }

    /// @brief The worker threads.
    namespace Threads
    {
        /// @brief The worker threads of a job system.
        class API IThreadPool;

        /// @brief One worker thread.
        class API IThread;
    }
}
