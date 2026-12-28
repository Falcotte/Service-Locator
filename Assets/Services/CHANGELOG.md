# Changelog

All notable changes to this package are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [2.0.1] - 2026-12-28

### Fixed

- Lookups and `WhenRegistered` now find a replacement registered by a deregistration handler while removing a destroyed service.

## [2.0.0] - 2026-11-21

### Added

- `ServiceLocator.TryGet<T>(out T service)`, which returns false without logging when the service is missing.
- `ServiceLocator.IsRegistered<T>()`.
- `ServiceLocator.WhenRegistered<T>(Action<T>)`, a one-shot callback for when a service is registered.
- `ServiceLocator.GetRegisteredServices(List<KeyValuePair<Type, IService>>)`, which fills a caller's list.
- `ServiceLocator.Verbose`, which controls routine registration logs. The Service Inspector toolbar toggles it and EditorPrefs remembers it.
- Edit Mode and Play Mode tests in `Tests/Editor` and `Tests/Runtime`.
- Assembly definitions `AngryKoala.Services`, `AngryKoala.Services.Editor`, `AngryKoala.Services.Tests.Editor` and `AngryKoala.Services.Tests.Runtime`.
- `package.json` for distribution as a UPM package from `Assets/Services`.

### Changed

- `ServiceLocator.Register<T>` and `Deregister<T>` take `T service` and `where T : class, IService`. The old `IService` parameter overloads are gone.
- `OnServiceRegistered` and `OnServiceDeregistered` pass `Action<Type, IService>`, so subscribers receive the type they are registered as.
- `ServiceLocator.Get<T>()` logs an error instead of a warning when the service is missing.
- `BaseService<T>` deregisters in `OnDestroy`. `OnDestroy` is protected virtual.
- Registration and deregistration logs are off by default and only appear when `Verbose` is on.
- The Service Inspector reads services through `ServiceLocator.GetRegisteredServices` instead of reflecting into `_servicesByType`.

### Fixed

- A destroyed `BaseService<T>` no longer stays registered and gets handed out. It deregisters in `OnDestroy`.
- `Deregister<T>` no longer removes whatever is registered as `T`. It removes only the instance passed in, so a refused duplicate cannot remove the original when it is destroyed.
- A destroyed service left in the registry is treated as missing: `Get` and `TryGet` clear it, and a new service can register in its place.
- The registry, the waiting callbacks and both events are reset at the start of every Play session, so nothing survives between sessions when domain reload is disabled.
- The Service Inspector shows the type a service is registered as, not a guess from the interfaces it implements.

### Removed

- Reflection access to `_servicesByType` from the Service Inspector.

## Upgrading from 1.x

- Code that sits in its own assembly definition must add a reference to `AngryKoala.Services`.
- Change `Register` and `Deregister` calls so they pass a concrete `T`. Services must implement `IService` and be `class` types.
- Update event subscribers to the `Action<Type, IService>` signature.
- Replace `Get` calls that relied on the warning with `TryGet` where the service may be missing. `Get` now logs an error.
- Subclasses of `BaseService<T>` that override `OnDestroy` must call `base.OnDestroy()`. Without it the service stays registered after it is destroyed.
- Turn `ServiceLocator.Verbose` on if you relied on the routine registration logs.
- Stop reading `_servicesByType` through reflection. Use `GetRegisteredServices` instead.
