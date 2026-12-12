using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Minimal static service locator. Services can be registered by interface or concrete type.
/// Usage: register in Awake/OnEnable (ServiceLocator.Register&lt;IFoo&gt;(this) or Register(this)),
/// unregister in OnDestroy/OnDisable, and call Get in Start or later (not Awake) to avoid order issues.
/// </summary>
public static class ServiceLocator
{
    private static readonly Dictionary<Type, object> services = new Dictionary<Type, object>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        services.Clear();
    }

    /// <summary>Registers a service for type T, replacing (with a warning) any previous one.</summary>
    public static void Register<T>(T service) where T : class
    {
        if (service == null) throw new ArgumentNullException(nameof(service));

        Type type = typeof(T);
        if (services.TryGetValue(type, out object existing) && !ReferenceEquals(existing, service))
            Debug.LogWarning("ServiceLocator: service " + type.Name + " already registered, replacing it.");

        services[type] = service;
    }

    /// <summary>Removes the service for T only if it is this same instance.</summary>
    public static void Unregister<T>(T service) where T : class
    {
        Type type = typeof(T);
        if (services.TryGetValue(type, out object existing) && ReferenceEquals(existing, service))
            services.Remove(type);
    }

    /// <summary>Returns the service for T or throws if it is not registered.</summary>
    public static T Get<T>() where T : class
    {
        if (services.TryGetValue(typeof(T), out object service)) return (T)service;
        throw new InvalidOperationException("Service " + typeof(T).Name + " not registered");
    }

    /// <summary>Returns true and the service if T is registered.</summary>
    public static bool TryGet<T>(out T service) where T : class
    {
        if (services.TryGetValue(typeof(T), out object found))
        {
            service = (T)found;
            return true;
        }

        service = null;
        return false;
    }

    /// <summary>True if a service for T is registered.</summary>
    public static bool Has<T>() where T : class
    {
        return services.ContainsKey(typeof(T));
    }
}
