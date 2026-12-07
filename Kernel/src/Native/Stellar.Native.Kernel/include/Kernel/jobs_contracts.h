// StellarEngine
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file include/Kernel/jobs_contracts.h
/// @brief Umbrella include for the job system contract surface: the status of a job, its state and the interfaces.
///
/// The C ABI the contracts sit on is JobSystem/Abi.h (included through Kernel/abi.h).
#pragma once
// ReSharper disable CppUnusedIncludeDirective

// Core
#include "../../JobSystem/Contracts/Core/Enums.h"
#include "../../JobSystem/Contracts/Core/JobState.h"

// Jobs and what they get while they run
#include "../../JobSystem/Contracts/Job/Interfaces.h"

// Ready queue
#include "../../JobSystem/Contracts/Queue/Interfaces.h"

// Scheduler
#include "../../JobSystem/Contracts/Scheduler/Interfaces.h"

// Worker threads
#include "../../JobSystem/Contracts/Threads/Interfaces.h"

// The job system as one service
#include "../../JobSystem/Contracts/System/Interfaces.h"
