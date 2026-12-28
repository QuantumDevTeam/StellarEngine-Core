// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Contracts/Scheduler/Interfaces.h
/// @brief The planner of jobs: dependencies, the state of every job, waiting.
/// Mirrors IJobScheduler of `Stellar.Kernel.JobSystem`.
///
/// Ownership: a job belongs to whoever made it and must outlive its end (a status that HasEnded()); the system only
/// points at it. Errors are StellarResult values; no call throws through a contract.
#pragma once

// lib's
#include <span>

// types
#include "JobSystem/Types.h" // NOLINT

// contracts
#include "JobSystem/Contracts/Core/JobState.h"

namespace Stellar::Native::Kernel::JobSystem::Scheduler
{
    /// @brief Plans jobs by their dependencies and hands the ready ones to the threads of its pool.
    ///
    /// The system is autonomous: a job given to Schedule() runs as soon as its dependencies have completed, nobody
    /// starts it. A thread that waits runs jobs meanwhile, so waiting from inside a job never blocks.
    class API IJobScheduler // NOLINT
    {
    public:
        virtual ~IJobScheduler() = default;

        /// @brief Returns whether threads take jobs.
        [[nodiscard]] virtual bool IsRunning() const noexcept = 0;

        /// @brief Gives a job to the planner; its dependencies are the jobs given before it.
        /// @return STELLAR_RESULT_ALREADY_EXISTS if a job with the same key has not ended.
        virtual StellarResult Schedule(Link<Job::IJob> job) = 0;

        /// @brief Gives jobs in order: a job may depend on one before it, not after it.
        /// @return The first error; the jobs before it are given.
        virtual StellarResult Schedule(std::span<const Ptr<Job::IJob>> jobs) = 0;

        /// @brief Returns the state of a job, live or remembered after its end; JobStatus::Unknown otherwise.
        [[nodiscard]] virtual JobState GetState(const StellarUid& job) const = 0;

        /// @brief The calling thread works for the scheduler until Stop().
        virtual void Run() = 0;

        /// @brief Stops the threads; running pieces finish, waiting jobs stay.
        virtual void Stop() = 0;

        /// @brief Waits until no job is left, working meanwhile.
        /// @param seconds How long at most; infinity (or less than 0) for ever.
        /// @return Whether every job has ended.
        virtual bool WaitForCompletion(double seconds) = 0;

        /// @brief Waits until a job has ended, working meanwhile.
        /// @return Whether it has ended; true for a job the scheduler does not know.
        virtual bool WaitFor(const StellarUid& job, double seconds) = 0;

        /// @brief Stops the threads, cancels every job no thread has started (JobCancelReasons::Reset) and forgets the
        /// ended ones; the running ones are asked to stop early.
        virtual void Reset() = 0;

        /// @brief WaitFor that helps only with that job and the ones it depends on, never with others. By default it is
        /// WaitFor.
        virtual bool WaitForOnly(const StellarUid& job, double seconds) { return WaitFor(job, seconds); }
    };

    must_be_abstract(IJobScheduler)
}
