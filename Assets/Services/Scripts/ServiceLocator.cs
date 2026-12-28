using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AngryKoala.Services
{
    public static class ServiceLocator
    {
        /// <summary>
        /// Logs every registration and deregistration. Off by default; in the Editor it follows the toggle in the
        /// Service Inspector.
        /// </summary>
        public static bool Verbose { get; set; }

        public static event Action<Type, IService> OnServiceRegistered;
        public static event Action<Type, IService> OnServiceDeregistered;

        private static readonly Dictionary<Type, IService> _servicesByType = new();
        private static readonly Dictionary<Type, Delegate> _pendingCallbacksByType = new();

        internal const string VerboseEditorPrefKey = "AngryKoala.Services.Verbose";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            _servicesByType.Clear();
            _pendingCallbacksByType.Clear();

            OnServiceRegistered = null;
            OnServiceDeregistered = null;

#if UNITY_EDITOR
            Verbose = UnityEditor.EditorPrefs.GetBool(VerboseEditorPrefKey, false);
#else
            Verbose = false;
#endif
        }

        public static void Register<T>(T service) where T : class, IService
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            Type type = typeof(T);

            if (_servicesByType.TryGetValue(type, out IService registeredService) && IsDestroyed(registeredService))
            {
                Remove(type, registeredService);
            }

            // Looked up again: a handler of the deregistered event may have registered a service of its own.
            if (_servicesByType.TryGetValue(type, out registeredService))
            {
                if (!ReferenceEquals(registeredService, service))
                {
                    Debug.LogWarning(
                        $"{GetDescription(service)} cannot register as {type.Name}: {GetDescription(registeredService)} is already registered",
                        service as Object);
                }

                return;
            }

            _servicesByType[type] = service;

            if (Verbose)
            {
                Debug.Log($"{GetDescription(service)} registered as {type.Name}", service as Object);
            }

            InvokeHandlers(OnServiceRegistered, type, service);
            InvokePendingCallbacks(service);
        }

        /// <summary>
        /// Removes the service only if it is the instance registered as <typeparamref name="T"/>.
        /// </summary>
        public static void Deregister<T>(T service) where T : class, IService
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            Type type = typeof(T);

            if (!_servicesByType.TryGetValue(type, out IService registeredService) ||
                !ReferenceEquals(registeredService, service))
            {
                if (Verbose)
                {
                    Debug.Log($"{GetDescription(service)} is not registered as {type.Name}", service as Object);
                }

                return;
            }

            Remove(type, service);
        }

        /// <summary>
        /// Returns the service registered as <typeparamref name="T"/>. Logs an error and returns null when there is
        /// none. Use <see cref="TryGet{T}"/> where the service may be missing.
        /// </summary>
        public static T Get<T>() where T : class, IService
        {
            if (TryGet(out T service))
            {
                return service;
            }

            Debug.LogError($"No service is registered as {typeof(T).Name}");
            return null;
        }

        public static bool TryGet<T>(out T service) where T : class, IService
        {
            Type type = typeof(T);

            if (_servicesByType.TryGetValue(type, out IService registeredService))
            {
                if (!IsDestroyed(registeredService))
                {
                    service = (T)registeredService;
                    return true;
                }

                Remove(type, registeredService);

                // Deregistration handlers may have registered a replacement before Remove returned.
                if (_servicesByType.TryGetValue(type, out IService replacement) && !IsDestroyed(replacement))
                {
                    service = (T)replacement;
                    return true;
                }
            }

            service = null;
            return false;
        }

        public static bool IsRegistered<T>() where T : class, IService
        {
            return TryGet<T>(out _);
        }

        /// <summary>
        /// Calls back at once when a service is registered as <typeparamref name="T"/>, otherwise once when one
        /// registers. A waiting callback is dropped when its target is a destroyed Unity object.
        /// </summary>
        public static void WhenRegistered<T>(Action<T> callback) where T : class, IService
        {
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }

            if (TryGet(out T service))
            {
                callback.Invoke(service);
                return;
            }

            Type type = typeof(T);

            _pendingCallbacksByType.TryGetValue(type, out Delegate pendingCallbacks);
            _pendingCallbacksByType[type] = Delegate.Combine(pendingCallbacks, callback);
        }

        /// <summary>
        /// Clears the list and fills it with every registered service and the type it is registered as. Destroyed
        /// services are left out.
        /// </summary>
        public static void GetRegisteredServices(List<KeyValuePair<Type, IService>> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();

            foreach (KeyValuePair<Type, IService> pair in _servicesByType)
            {
                if (!IsDestroyed(pair.Value))
                {
                    results.Add(pair);
                }
            }
        }

        private static void Remove(Type type, IService service)
        {
            _servicesByType.Remove(type);

            if (Verbose)
            {
                Debug.Log($"{GetDescription(service)} deregistered as {type.Name}");
            }

            InvokeHandlers(OnServiceDeregistered, type, service);
        }

        private static void InvokeHandlers(Action<Type, IService> handlers, Type type, IService service)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<Type, IService>)handler).Invoke(type, service);
                }
                catch (Exception exception)
                {
                    LogCallbackException($"A handler of a {type.Name} service event threw an exception", exception,
                        handler.Target);
                }
            }
        }

        private static void InvokePendingCallbacks<T>(T service) where T : class, IService
        {
            if (!_pendingCallbacksByType.Remove(typeof(T), out Delegate pendingCallbacks))
            {
                return;
            }

            foreach (Delegate pendingCallback in pendingCallbacks.GetInvocationList())
            {
                var callback = (Action<T>)pendingCallback;

                if (callback.Target is Object unityTarget && unityTarget == null)
                {
                    continue;
                }

                try
                {
                    callback.Invoke(service);
                }
                catch (Exception exception)
                {
                    LogCallbackException($"A callback waiting for {typeof(T).Name} threw an exception", exception,
                        callback.Target);
                }
            }
        }

        #region Utility

        private static bool IsDestroyed(IService service)
        {
            return service is Object unityObject && unityObject == null;
        }

        private static string GetDescription(IService service)
        {
            return service.GetType().Name;
        }

        private static void LogCallbackException(string message, Exception exception, object target)
        {
            if (target is Object unityObject)
            {
                Debug.LogError(message, unityObject);
                Debug.LogException(exception, unityObject);
                return;
            }

            Debug.LogError(message);
            Debug.LogException(exception);
        }

        #endregion
    }
}
