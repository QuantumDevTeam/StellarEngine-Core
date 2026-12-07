// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Contracts/Threads/Interfaces.h
/// @brief The worker threads of a job system, and one of them.
/// Mirrors IThreadPool and IThread of `Stellar.Kernel.JobSystem`.
///
/// Ownership: a job belongs to whoever made it and must outlive its end (a status that HasEnded()); the system only
/// points at it. Errors are StellarResult values; no call throws through a contract.
#pragma once

// types
#include "JobSystem/Types.h" // NOLINT

namespace Stellar::Native::Kernel::JobSystem::Threads
{
    /// @brief The worker threads of a job system. They sleep while the queue is empty.
    class API IThreadPool // NOLINT
    {
    public:
        virtual ~IThreadPool() = default;

        /// @brief Returns the ready queue the threads take from.
        [[nodiscard]] virtual Ptr<Queue::IJobQueue> GetJobQueue() noexcept = 0;

        /// @brief Returns the number of threads.
        [[nodiscard]] virtual uint32_t GetThreadCount() const noexcept = 0;

        /// @brief Starts threads; a running pool is stopped first (its running pieces finish).
        /// @return STELLAR_RESULT_INVALID_ARGUMENT for 0 threads.
        virtual StellarResult Start(uint32_t threads) = 0;

        /// @brief Stops the threads after their current pieces; the queue stays.
        /// @param wait Blocks until they have exited.
        virtual void Stop(bool wait) = 0;

        /// @brief Changes the number of threads; the queue stays.
        virtual StellarResult Resize(uint32_t threads, bool wait) = 0;
    };

    must_be_abstract(IThreadPool)

    /// @brief One worker thread.
    class API IThread // NOLINT
    {
    public:
        virtual ~IThread() = default;

        /// @brief Returns the identifier the operating system gives the thread; 0 before it starts.
        [[nodiscard]] virtual uint64_t GetNativeId() const noexcept = 0;

        /// @brief Returns whether the thread runs.
        [[nodiscard]] virtual bool IsAlive() const noexcept = 0;

        /// @brief Starts the thread; does nothing if it runs.
        virtual void Start() = 0;

        /// @brief Blocks until the thread has exited; returns at once if it never started.
        virtual void Join() = 0;
    };

    must_be_abstract(IThread)
}
