using System;
using UnityEngine;

/// <summary>Common contract for local preview and future server-driven map-state adapters.</summary>
public interface IL2MapStateController
{
    int ActorCount { get; }
    void Initialize(L2MapStateActor[] actors);
    void ApplyState();
    void ResetState();
}

/// <summary>
/// Dependency-injected base: controllers receive their map actors from the composition root
/// instead of searching every loaded scene or owning a global singleton.
/// </summary>
public abstract class L2MapStateControllerBase : MonoBehaviour, IL2MapStateController
{
    [HideInInspector, SerializeField] protected L2MapStateActor[] _actors = Array.Empty<L2MapStateActor>();

    public int ActorCount => _actors != null ? _actors.Length : 0;

    public virtual void Initialize(L2MapStateActor[] actors)
    {
        _actors = actors ?? Array.Empty<L2MapStateActor>();
    }

    public abstract void ApplyState();
    public abstract void ResetState();
}
