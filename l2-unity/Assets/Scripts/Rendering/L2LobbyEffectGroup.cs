using UnityEngine;

/// <summary>Keeps one class/race emitter inactive until the lobby selects its original event id and command.</summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public sealed class L2LobbyEffectGroup : MonoBehaviour
{
    [SerializeField] int _eventId = -1;
    [SerializeField] int _eventCmd = -1;
    [SerializeField] L2LobbyEffectDirector _director;

    public int EventId => _eventId;
    public int EventCmd => _eventCmd;

    public void Configure(int eventId, int eventCmd, L2LobbyEffectDirector director)
    {
        _eventId = eventId;
        _eventCmd = eventCmd;
        _director = director;
        Apply(director);
    }

    public void Apply(L2LobbyEffectDirector director)
    {
        _director = director;
        bool visible = director != null && director.IsSelected(_eventId, _eventCmd);

        // All authored parts belong to this one native variant. The previous test-only
        // actor filter hid feathers, flares and other race-specific layers.
        foreach (Transform child in transform)
        {
            if (!child.gameObject.activeSelf)
                child.gameObject.SetActive(true);
        }

        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);
        if (!visible || !Application.isPlaying)
            return;
        foreach (Transform child in transform)
            L2MapEffectBootstrap.EnsureStarted(child);
    }
}
