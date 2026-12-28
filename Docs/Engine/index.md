<p align="center"><img src="../../Shared/Branding/stellar_1x1.svg" alt="StellarEngine" width="160"/></p>

# StellarEngine

- [README.md](https://github.com/QuantumDevTeam/StellarEngine-Mono#readme)

A hypermodular game engine: a minimal contractual kernel, a core over it, and modules that each do one thing and can be
taken out, replaced or reused in another product. This site is the engine as a whole: the guide, the core with its API,
and every module of the release.

```powershell
irm https://quantumdevteam.github.io/StellarEngine-Core/install.ps1 | iex
```

## The guide

- [Installing](Install.md) and [setting up the machine](PostInstallSetup.md)
- [Architecture](Architecture.md) and [design philosophy](DesignPhilosophy.md)
- [Modules](Modules.md): how they are found, built, referenced and checked
- [Installation and repositories](Repository.md): the layout, the components, the mirror and the releases
- [Marks](Marks.md), [writing the documentation](Documentation.md), [questions](FAQ.md)
- [Git policy](GitPolicy.md) and [versioning](Versioning.md)

## The components

| Component | What it is |
|---|---|
| [Core](../index.md) | the kernel, the core, the runtime, the SDK and the tools: what every module stands on |
| [Stellar.LoggingSystem](../../modules/Stellar.LoggingSystem/Docs/index.md) | the loggers of the engine |
| [Stellar.FileSystem](../../modules/Stellar.FileSystem/Docs/index.md) | the file system: the folders of the engine, safe writes |
| [Stellar.TimingSystem](../../modules/Stellar.TimingSystem/Docs/index.md) | what a game does with the clocks: holds, freezes, slow motion, timers, time sources |
| [Stellar.JobSystem](../../modules/Stellar.JobSystem/Docs/index.md) | the job system: worker threads, a ready queue, dependencies; released, not used by the runtime yet |
