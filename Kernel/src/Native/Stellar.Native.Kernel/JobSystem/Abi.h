// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file JobSystem/Abi.h
/// @brief Aggregate include for the C ABI of the job system: what C#, C++ and the job system module exchange.
///
/// The job system is a module (Stellar.JobSystem). Its native part owns the worker threads, the ready queue and the
/// planner of dependencies, so a job given by native code and a job given by C# run on the same threads, wait for each
/// other and fail the same way. The C++ contracts above it are in Kernel/jobs_contracts.h.
///
///     Abi/JobStatus.h          where a job is
///     Abi/JobCancelReasons.h   why it was cancelled
///     Abi/JobResult.h          what it ended with, and the callback that tells it
///     Abi/JobDesc.h            what to run and after what
///     Abi/JobSystemDesc.h      how a system is made, and the opaque system
#ifndef STELLAR_KERNEL_JOBSYSTEM_ABI_H
#define STELLAR_KERNEL_JOBSYSTEM_ABI_H
// ReSharper disable CppUnusedIncludeDirective

#include "Abi/JobStatus.h"
#include "Abi/JobCancelReasons.h"
#include "Abi/JobResult.h"
#include "Abi/JobDesc.h"
#include "Abi/JobSystemDesc.h"

#endif
