// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Contracts/Core/JobState.h
/// @brief The state of a job, as C++ sees StellarJobResult of the ABI. Mirrors `Stellar.Kernel.JobSystem.JobState`.
#pragma once

// types (StellarJobResult of the ABI comes with Kernel/kernel.h)
#include "JobSystem/Types.h" // NOLINT

// contracts
#include "JobSystem/Contracts/Core/Enums.h"

namespace Stellar::Native::Kernel::JobSystem
{
    /// @brief The state of a job: live, or what it ended with.
    struct JobState
    {
        /// @brief The key of the job.
        StellarUid Job{};

        /// @brief Where it is.
        JobStatus Status = JobStatus::Unknown;

        /// @brief Why it was cancelled; None otherwise.
        JobCancelReasons CancelReasons = JobCancelReasons::None;

        /// @brief The job whose failure or cancellation started it all, or the unknown dependency; null when none.
        StellarUid Cause{};

        /// @brief The error of a failed job; STELLAR_RESULT_OK otherwise.
        StellarResult Code = STELLAR_RESULT_OK;

        /// @brief Returns whether the job has ended: completed, failed or cancelled.
        [[nodiscard]] constexpr bool HasEnded() const noexcept { return JobSystem::HasEnded(Status); }

        /// @brief Reads the state of the ABI (the message is not kept: it lives only while a callback runs).
        [[nodiscard]] static constexpr JobState FromAbi(const StellarJobResult& result) noexcept
        {
            return {
                .Job = result.key,
                .Status = static_cast<JobStatus>(result.status),
                .CancelReasons = static_cast<JobCancelReasons>(result.cancelReasons),
                .Cause = result.cause,
                .Code = result.code
            };
        }
    };

    static_assert(std::is_trivially_copyable_v<JobState>, "JobState must stay a plain value");
}
