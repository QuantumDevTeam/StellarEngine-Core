// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Contracts/Core/Enums/JobCancelReasons.h
/// @brief Why a job was cancelled, as C++ sees STELLAR_JOB_CANCEL_REASON_* of the ABI.
/// Mirrors `Stellar.Kernel.JobSystem.JobCancelReasons`.
#pragma once
// ReSharper disable CppClangTidyPerformanceEnumSize

// types (the ABI of STELLAR_JOB_CANCEL_REASON_* and IsFlagEnum come with Kernel/kernel.h)
#include "JobSystem/Types.h" // NOLINT

namespace Stellar::Native::Kernel::JobSystem
{
    /// @brief Why a job was cancelled: flags. A job cancelled because of another one takes over its reasons, so the
    /// end of a chain still tells what happened at its start.
    enum class API JobCancelReasons : uint32_t
    {
        None                = STELLAR_JOB_CANCEL_REASON_NONE,                 ///< Not cancelled.
        DependencyFailed    = STELLAR_JOB_CANCEL_REASON_DEPENDENCY_FAILED,    ///< A job it depends on failed.
        DependencyCancelled = STELLAR_JOB_CANCEL_REASON_DEPENDENCY_CANCELLED, ///< A job it depends on was cancelled.
        UnknownDependency   = STELLAR_JOB_CANCEL_REASON_UNKNOWN_DEPENDENCY,   ///< It depends on a job nobody knows.
        Reset               = STELLAR_JOB_CANCEL_REASON_RESET,                ///< The system was reset before it ran.
        Taken               = STELLAR_JOB_CANCEL_REASON_TAKEN,                ///< It was taken out of the ready queue.
        Cleared             = STELLAR_JOB_CANCEL_REASON_CLEARED,              ///< The queue was cleared before it ran.
    };

    static_assert(sizeof(JobCancelReasons) == sizeof(StellarJobResult::cancelReasons),
                  "JobCancelReasons are the cancel reasons of the ABI");

    /// @brief Returns the name of a single reason.
    /// @return Static name, or "unknown" for combined masks.
    inline const char* to_string(JobCancelReasons e)
    {
        switch (e)
        {
        case JobCancelReasons::None: return "None";
        case JobCancelReasons::DependencyFailed: return "DependencyFailed";
        case JobCancelReasons::DependencyCancelled: return "DependencyCancelled";
        case JobCancelReasons::UnknownDependency: return "UnknownDependency";
        case JobCancelReasons::Reset: return "Reset";
        case JobCancelReasons::Taken: return "Taken";
        case JobCancelReasons::Cleared: return "Cleared";
        default: return "unknown";
        }
    }
}

namespace Stellar::Native // opt-in flags // NOLINT
{
    // ReSharper disable once CppRedundantQualifier
    template <> struct IsFlagEnum<Kernel::JobSystem::JobCancelReasons> : std::true_type {};
}
