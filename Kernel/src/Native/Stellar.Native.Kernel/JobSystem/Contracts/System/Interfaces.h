// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Contracts/System/Interfaces.h
/// @brief The job system as one service: the planner, the ready queue and the worker threads.
/// Mirrors IJobSystem of `Stellar.Kernel.JobSystem`.
///
/// Ownership: the system owns its parts, they live as long as it does. Errors are StellarResult values; no call throws
/// through a contract.
#pragma once

// types
#include "JobSystem/Types.h" // NOLINT

namespace Stellar::Native::Kernel::JobSystem::System
{
    /// @brief The job system of an engine: the planner, the ready queue and the worker threads, as one service.
    ///
    /// Each engine has its own; nothing of it is global. Destroying it stops the threads and cancels every job left
    /// (JobCancelReasons::Reset).
    class API IJobSystem // NOLINT
    {
    public:
        virtual ~IJobSystem() = default;

        /// @brief Returns the planner of jobs.
        [[nodiscard]] virtual Link<Scheduler::IJobScheduler> GetScheduler() noexcept = 0;

        /// @brief Returns the worker threads, with the ready queue they take from.
        [[nodiscard]] virtual Link<Threads::IThreadPool> GetPool() noexcept = 0;

        /// @brief Returns the number of jobs that have not ended.
        [[nodiscard]] virtual uint32_t GetPendingCount() const noexcept = 0;
    };

    must_be_abstract(IJobSystem)
}
