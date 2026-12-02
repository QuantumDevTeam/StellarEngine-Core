// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Contracts/Job/Interfaces.h
/// @brief A job: a unit of work over a range of parts, and what it gets while it runs.
/// Mirrors IJob and IJobContext of `Stellar.Kernel.JobSystem`.
///
/// Ownership: a job belongs to whoever made it and must outlive its end (a status that HasEnded()); the system only
/// points at it. Errors are StellarResult values; no call throws through a contract.
#pragma once

// lib's
#include <span>

// types
#include "JobSystem/Types.h" // NOLINT

namespace Stellar::Native::Kernel::JobSystem::Job
{
    /// @brief A unit of work over the parts [0, GetCount()): the system calls Execute() with pieces of at most
    /// GetGrain() parts, maybe on several threads at once. A single job has one part.
    ///
    /// The job runs once every job of GetDependencies() has completed; if one fails or is cancelled, this one is
    /// cancelled and its state tells why.
    class API IJob // NOLINT
    {
    public:
        virtual ~IJob() = default;

        /// @brief Returns the key other jobs depend on; a null key for a job nobody can wait for.
        [[nodiscard]] virtual StellarUid GetUid() const noexcept = 0;

        /// @brief Returns the priority: higher runs first among ready jobs.
        [[nodiscard]] virtual int32_t GetPriority() const noexcept = 0;

        /// @brief Returns the keys of the jobs to wait for.
        /// @return A view valid until the job is given to a scheduler returns; may be empty.
        [[nodiscard]] virtual std::span<const StellarUid> GetDependencies() const noexcept = 0;

        /// @brief Returns the number of parts; 0 completes the job without a call.
        [[nodiscard]] virtual uint32_t GetCount() const noexcept = 0;

        /// @brief Returns the parts one call runs at most; at least 1.
        [[nodiscard]] virtual uint32_t GetGrain() const noexcept = 0;

        /// @brief Runs the parts [begin, end).
        /// @param context What the job gets while it runs.
        /// @return STELLAR_RESULT_OK, or the error that fails the whole job: the pieces not started are skipped.
        /// @note Pieces of one job may run at once on several threads: touch only what belongs to the parts.
        virtual StellarResult Execute(Link<IJobContext> context, uint32_t begin, uint32_t end) = 0;

        /// @brief Tells the job that it ended, once, whatever the status; not called for a job taken out of the queue
        /// (IJobQueue::TryDequeue). Called outside every lock, on the thread that ended it.
        /// @param state What it ended with.
        /// @param message What a failed job told; valid only during the call.
        /// @note The system never touches the job after this call: the job may free itself here.
        virtual void OnEnded(Link<const JobState> state, StellarStringView message) noexcept
        {
            (void)state;
            (void)message;
        }
    };

    must_be_abstract(IJob)

    /// @brief What a job gets while it runs.
    class API IJobContext // NOLINT
    {
    public:
        virtual ~IJobContext() = default;

        /// @brief Returns the job that runs.
        [[nodiscard]] virtual Link<IJob> GetJob() const noexcept = 0;

        /// @brief Returns the scheduler that runs it.
        [[nodiscard]] virtual Ptr<Scheduler::IJobScheduler> GetScheduler() const noexcept = 0;

        /// @brief Returns whether the job is asked to stop early (a reset, a stop without waiting).
        /// @note Check it now and then in a long job, and return when it is set.
        [[nodiscard]] virtual bool IsCancellationRequested() const noexcept = 0;
    };

    must_be_abstract(IJobContext)
}
