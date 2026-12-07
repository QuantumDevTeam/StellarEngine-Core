// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Contracts/Core/Enums/JobStatus.h
/// @brief Where a job is, as C++ sees STELLAR_JOB_STATUS_* of the ABI. Mirrors `Stellar.Kernel.JobSystem.JobStatus`.
#pragma once
// ReSharper disable CppClangTidyPerformanceEnumSize

// types (the ABI of STELLAR_JOB_STATUS_* comes with Kernel/kernel.h)
#include "JobSystem/Types.h" // NOLINT

namespace Stellar::Native::Kernel::JobSystem
{
    /// @brief Where a job is.
    enum class API JobStatus : int32_t
    {
        Unknown   = STELLAR_JOB_STATUS_UNKNOWN,   ///< The status is not known: never given, or forgotten since.
        Waiting   = STELLAR_JOB_STATUS_WAITING,   ///< Waits for the jobs it depends on.
        Ready     = STELLAR_JOB_STATUS_READY,     ///< In the ready queue, no part has started.
        Running   = STELLAR_JOB_STATUS_RUNNING,   ///< At least one part has started.
        Completed = STELLAR_JOB_STATUS_COMPLETED, ///< Every part has run without an error.
        Failed    = STELLAR_JOB_STATUS_FAILED,    ///< A part returned an error or threw.
        Cancelled = STELLAR_JOB_STATUS_CANCELLED, ///< Never ran, or stopped before every part ran: see the reasons.
    };

    static_assert(sizeof(JobStatus) == sizeof(StellarJobResult::status),
                  "JobStatus is the status of the ABI");

    /// @brief Returns whether a job with this status has ended: completed, failed or cancelled.
    [[nodiscard]] constexpr bool HasEnded(JobStatus status) noexcept
    {
        return status == JobStatus::Completed || status == JobStatus::Failed || status == JobStatus::Cancelled;
    }

    /// @brief Returns the name of a status.
    inline const char* to_string(JobStatus e)
    {
        switch (e)
        {
        case JobStatus::Unknown: return "Unknown";
        case JobStatus::Waiting: return "Waiting";
        case JobStatus::Ready: return "Ready";
        case JobStatus::Running: return "Running";
        case JobStatus::Completed: return "Completed";
        case JobStatus::Failed: return "Failed";
        case JobStatus::Cancelled: return "Cancelled";
        default: return "unknown";
        }
    }
}
