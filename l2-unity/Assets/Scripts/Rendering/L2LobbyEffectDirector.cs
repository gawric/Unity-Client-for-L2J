using System;
using UnityEngine;

/// <summary>Map-local selection gate for the Classic lobby's custom EventCmd 7/8 class effects.</summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public sealed class L2LobbyEffectDirector : MonoBehaviour
{
    [SerializeField] L2LobbyEffectGroup[] _groups = Array.Empty<L2LobbyEffectGroup>();
    [SerializeField] int _selectedPlayEventId = -1;
    [SerializeField] int _selectedShowEventId = -1;

    // TEST ONLY: show one captured variant until a character is selected.
    // The original client starts these effects from L2CharSelectEventTrigger.
    // Never combine this fallback with the selected race: all variants share the spawn point.
    [SerializeField] bool _showCapturedEffectsForTest = true;
    [SerializeField] int _capturedTestEventId = 5;
    [SerializeField] int _capturedTestEventCmd = 7;

    public int SelectedEventId => _selectedShowEventId >= 0 ? _selectedShowEventId : _selectedPlayEventId;
    public int GroupCount => _groups.Length;
    public int CapturedTestEventId => _showCapturedEffectsForTest ? _capturedTestEventId : -1;
    public int CapturedTestEventCmd => _showCapturedEffectsForTest ? _capturedTestEventCmd : -1;

    void OnEnable()
    {
        Apply();
    }

    void OnValidate()
    {
        Apply();
    }

    void Update()
    {
        // Lobby01-only manual preview. Do not react to editor keys outside Play Mode.
        if (!Application.isPlaying || !_showCapturedEffectsForTest)
            return;

        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            SelectTestVariant(1);
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            SelectTestVariant(2);
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            SelectTestVariant(3);
        else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4))
            SelectTestVariant(4);
        else if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5))
            SelectTestVariant(5);
    }

    public void Configure(L2LobbyEffectGroup[] groups)
    {
        _groups = groups ?? Array.Empty<L2LobbyEffectGroup>();
        Apply();
    }

    public bool IsSelected(int eventId, int eventCmd)
    {
        bool hasSelection = _selectedPlayEventId >= 0 || _selectedShowEventId >= 0;
        if (_showCapturedEffectsForTest && !hasSelection)
            return eventId == _capturedTestEventId && eventCmd == _capturedTestEventCmd;

        if (eventCmd == 7)
            return _selectedPlayEventId >= 0 && _selectedPlayEventId == eventId;
        if (eventCmd == 8)
            return _selectedShowEventId >= 0 && _selectedShowEventId == eventId;
        return false;
    }

    /// <summary>Compatibility helper for editor checks that provide only one original event id.</summary>
    public void SelectEvent(int eventId)
    {
        foreach (L2LobbyEffectGroup group in _groups)
        {
            if (group == null || group.EventId != eventId)
                continue;
            if (group.EventCmd == 7)
                SelectEvents(eventId, -1);
            else
                SelectEvents(-1, eventId);
            return;
        }
        ClearSelection();
    }

    /// <summary>Applies the two independent native L2CharSelectEventTrigger arguments.</summary>
    public void SelectEvents(int playEventId, int showEventId)
    {
        _selectedPlayEventId = playEventId;
        _selectedShowEventId = showEventId;
        Apply();
    }

    /// <summary>Switches the same native event pairs that CharacterSelector uses.</summary>
    public void SelectTestVariant(int variant)
    {
        int playEventId;
        int showEventId;
        string label;
        switch (variant)
        {
            case 1:
                playEventId = -1;
                showEventId = 0;
                label = "Human Fighter";
                break;
            case 2:
                playEventId = -1;
                showEventId = 18;
                label = "Elven Fighter";
                break;
            case 3:
                playEventId = -1;
                showEventId = 31;
                label = "Dark Fighter";
                break;
            case 4:
                playEventId = -1;
                showEventId = 38;
                label = "Dark Mage";
                break;
            case 5:
                playEventId = 31;
                showEventId = -1;
                label = "High Elf";
                break;
            default:
                return;
        }

        SelectEvents(playEventId, showEventId);
        if (Application.isPlaying)
            Debug.Log("L2_LOBBY_TEST key=" + variant + " race=" + label
                + " play=" + playEventId + " show=" + showEventId);
    }

    public void ClearSelection()
    {
        _selectedPlayEventId = -1;
        _selectedShowEventId = -1;
        Apply();
    }

    void Apply()
    {
        foreach (L2LobbyEffectGroup group in _groups)
        {
            if (group != null)
                group.Apply(this);
        }
    }
}
