// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

#include "Wrapper/Counter.cli.h"

// #<{{Mark.WIP}}> an example to replace
namespace {{ModuleNamespace}}
{
    Counter::Counter() :
        _native(Native::NativeNew<nm::Counter>()) {}

    Counter::~Counter()
    {
        this->!Counter();
        GC::SuppressFinalize(this);
    }

    Counter::!Counter()
    {
        delete _native;
        _native = nullptr;
    }

    nm::Counter& Counter::Instance()
    {
        if (_native == nullptr)
            throw gcnew ObjectDisposedException("Counter");

        return *_native;
    }

    Int64 Counter::Total::get()
    {
        return Native::NativeCall<&nm::Counter::GetTotal>(Instance());
    }

    Int64 Counter::Add(Int64 value)
    {
        return Native::NativeCall<&nm::Counter::Add>(Instance(), static_cast<int64_t>(value));
    }
}
