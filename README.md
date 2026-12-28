# Angry Koala Services

A static service registry for Unity. A service registers under an interface, and consumers resolve it by that interface. The module is one part of the AngryKoala module set and has no dependencies on other modules.

**Use it for**

- Asking a system for something, for example `IAudioService` or `ISaveService`.
- Telling one system to do something, for example `IAudioService.PlaySound(clip)`.

**Do not use it for**

- Announcing that something happened. Publish a signal on the SignalBus instead.
- Dependency injection. The locator has no container, no scopes and no constructor injection.
- More than one instance per interface. Registering a second live service under the same interface is refused.

## Requirements

- Unity 6000.3 or later, as declared in `package.json`.
- No other AngryKoala modules and no UPM packages.
- Tests need `com.unity.test-framework`.

## Install

Add the package to the project's `Packages/manifest.json`:

```json
"com.angrykoala.services": "https://github.com/Falcotte/Service-Locator.git?path=/Assets/Services#v2.0.1"
```

Unity does not resolve git dependencies between packages. Each AngryKoala module must be listed in the project's own `manifest.json`.

## Scene setup

`ServiceLocator` is static. Add the components that implement your services to their owning scenes. Derive each from `BaseService<T>` and implement its service interface `T`.

## Public interface

```csharp
public static class ServiceLocator
{
    // Logs registration and deregistration lines. Follows the Service Inspector toggle in the Editor. Off in player builds unless set in code.
    public static bool Verbose { get; set; }

    // Raised after a service is registered. Arguments: the type it is registered as, and the service.
    public static event Action<Type, IService> OnServiceRegistered;

    // Raised after a service is removed. Arguments: the type it was registered as, and the service.
    public static event Action<Type, IService> OnServiceDeregistered;

    // Registers the service as T. Throws ArgumentNullException for null. A live service already registered as T is kept and a warning is logged.
    public static void Register<T>(T service) where T : class, IService;

    // Removes the service only if it is the instance registered as T. Throws ArgumentNullException for null.
    public static void Deregister<T>(T service) where T : class, IService;

    // Returns the service registered as T. Logs an error and returns null if there is none.
    public static T Get<T>() where T : class, IService;

    // Returns true and the service if one is registered as T. Returns false without logging otherwise.
    public static bool TryGet<T>(out T service) where T : class, IService;

    // Returns true if a service is registered as T.
    public static bool IsRegistered<T>() where T : class, IService;

    // Calls back at once if a service is registered as T, otherwise once when one registers. Throws ArgumentNullException for null.
    public static void WhenRegistered<T>(Action<T> callback) where T : class, IService;

    // Clears the list and fills it with every registered service and the type it is registered as. Destroyed services are left out.
    public static void GetRegisteredServices(List<KeyValuePair<Type, IService>> results);
}

public interface IService
{
    // Registers this instance as its service type. Called by the service itself.
    void Register();

    // Removes this instance from the locator. Called by the service itself.
    void Deregister();
}

public abstract class BaseService<T> : MonoBehaviour, IService where T : class, IService
{
    // When true (the default), Awake registers this component. Set in the Inspector.
    protected bool _autoRegister = true;

    // Registers this component when _autoRegister is true. Override it and call base.Awake().
    protected virtual void Awake();

    // Registers this component as T. Logs an error if it does not implement T.
    public void Register();

    // Deregisters this component if it is the instance registered as T.
    public void Deregister();

    // Deregisters this component. Override it and call base.OnDestroy().
    protected virtual void OnDestroy();
}
```

## Example

A service interface, a service component, and a consumer that resolves the service once in `Start`.

```csharp
using AngryKoala.Services;
using UnityEngine;

public interface IAudioService : IService
{
    void PlaySound(AudioClip clip);
}

public sealed class AudioService : BaseService<IAudioService>, IAudioService
{
    public void PlaySound(AudioClip clip)
    {
        AudioSource.PlayClipAtPoint(clip, Vector3.zero);
    }
}

public sealed class Player : MonoBehaviour
{
    [SerializeField] private AudioClip _jumpClip;

    private IAudioService _audioService;

    private void Start()
    {
        _audioService = ServiceLocator.Get<IAudioService>();
    }

    private void Jump()
    {
        _audioService.PlaySound(_jumpClip);
    }
}
```

Use `TryGet` when the service may legitimately be missing:

```csharp
if (ServiceLocator.TryGet(out IAudioService audioService))
{
    audioService.PlaySound(_jumpClip);
}
```

Use `WhenRegistered` to act once the service exists, whether it already does or registers later:

```csharp
ServiceLocator.WhenRegistered<IAudioService>(audioService => audioService.PlaySound(_jumpClip));
```

<a id="rules"></a>

## Lifecycle

- A service registers in `Awake`, and its `Awake` does not touch other services.
- Resolve services in `Start` or later, or use `WhenRegistered`. All services have registered by then.
- A subclass that overrides `Awake` or `OnDestroy` must call the base method. A `private OnDestroy` in a subclass hides the base method, so the service never deregisters.
- A destroyed Unity service is treated as missing. Its slot can be taken by a new service.
- `WhenRegistered` callbacks run once. A waiting callback is dropped only when its target is a destroyed Unity object. A lambda that captures locals is not detected, so it is kept.
- On registration, `OnServiceRegistered` is raised first, then the waiting `WhenRegistered` callbacks run.
- Reloading a scene that holds a service works: the old service deregisters before the new one registers.
- The locator's static state is reset at the start of every Play session, so it works with domain reload disabled.

## Errors

- `Get` on a missing service logs an error. Use `TryGet` when the service may be missing, including in `OnDisable` and `OnDestroy` during shutdown.
- A duplicate registration is refused with a warning. The first service stays.
- An exception in an event handler or in a waiting callback is logged and does not stop the others. A callback that `WhenRegistered` calls at once is not wrapped: its exception reaches the caller.

## Logging

- Errors and warnings are always logged.
- Routine registration lines are logged only when `ServiceLocator.Verbose` is on.
- In the Editor, the Verbose toggle in the Service Inspector toolbar sets `Verbose` and is remembered in EditorPrefs.
- In player builds `Verbose` is off unless code sets it.

## Service Inspector

Open it from **Angry Koala > Services > Service Inspector**. It works in Play Mode only.

It lists each registered service with:

- The interface it is registered as.
- The implementation type.
- A Ping button that selects the service's GameObject in the Hierarchy. The button is disabled for services that are not Unity objects.

The toolbar has Refresh, a Verbose toggle, and an Auto-refresh toggle. Auto-refresh is on by default and remembered in EditorPrefs.

## Tests

For a Git package install, include `com.angrykoala.services` in `testables` in the project manifest. Run `ServiceLocatorTests` in Edit Mode and `BaseServiceTests` in Play Mode. Deregister test services in teardown. The reset method is internal.

## Verified platforms

The Game Development Template uses this package in the Unity 6000.6.4f1 Editor. Device behavior is unverified.
