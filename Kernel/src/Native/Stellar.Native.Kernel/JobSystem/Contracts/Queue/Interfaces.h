// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Contracts/Queue/Interfaces.h
/// @brief The ready queue: jobs whose dependencies have completed, highest priority first.
/// Mirrors IJobQueue of `Stellar.Kernel.JobSystem`.
///
/// Ownership: a job belongs to whoever made it and must outlive its end (a status that HasEnded()); the system only
/// points at it. Errors are StellarResult values; no call throws through a contract.
#pragma once

// types
#include "JobSystem/Types.h" // NOLINT

namespace Stellar::Native::Kernel::JobSystem::Queue
{
    /// @brief The ready queue: jobs whose dependencies have completed, highest priority first.
    ///
    /// A job enqueued here skips the planner: its dependencies are not looked at.
    class API IJobQueue // NOLINT
    {
    public:
        virtual ~IJobQueue() = default;

        /// @brief Returns the number of jobs some of whose parts no thread has taken yet.
        [[nodiscard]] virtual uint32_t GetTaskCount() const noexcept = 0;

        /// @brief Returns whether the queue is empty at the moment.
        [[nodiscard]] virtual bool IsEmpty() const noexcept = 0;

        /// @brief Puts a job straight into the queue.
        /// @return STELLAR_RESULT_ALREADY_EXISTS if a job with the same key has not ended.
        virtual StellarResult Enqueue(Link<Job::IJob> job) = 0;

        /// @brief Takes out the first job no thread has started: it counts as cancelled (JobCancelReasons::Taken),
        /// and so do the jobs that depend on it.
        /// @return The job, or null when there is none.
        virtual Ptr<Job::IJob> TryDequeue() = 0;

        /// @brief Cancels every job no thread has started (JobCancelReasons::Cleared), and those that depend on them.
        virtual void Clear() = 0;
    };

    must_be_abstract(IJobQueue)
}
