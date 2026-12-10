using System.Collections;
using System.Collections.Generic;


using UnityEngine;

using UnityEngine.UIElements;
using VContainer;

public class CharCreationWindow : L2Window {
    [Inject] LoginRuntime _login;
    private VisualTreeAsset _arrowInputTemplate;
    private ArrowInputManipulator hairstyleManipulator;
    private ArrowInputManipulator hairColorManipulator;
    private ArrowInputManipulator faceManipulator;
    private ArrowInputManipulator genderManipulator;
    private ArrowInputManipulator classManipulator;
    private ArrowInputManipulator raceManipulator;
    private TextField userInputField;
    private VisualElement pawnRotateWindow;
    private Label labelError;
    private Button pawnZoominButton;
    private List<PlayerTemplates> _playerTemplates;
    private bool isInit = false;
    private static CharCreationWindow _instance;
    public static CharCreationWindow Instance { get { return _instance; } }

    private void Awake() {
        if (_instance == null) {
            _instance = this;
        } else {
            Destroy(this);
        }
    }

    private void OnDestroy() {
        _instance = null;
    }

    protected override void LoadAssets() {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Login/CharCreationWindow");
        _arrowInputTemplate = LoadAsset("Data/UI/_Elements/Template/ArrowInput");
    }

    public void SetPlayerTemplates(List<PlayerTemplates> playerTemplates)
    {
        if(_playerTemplates != null)
        {
            if (_playerTemplates.Count > 0) _playerTemplates.Clear();
        }
        
        _playerTemplates = playerTemplates;
    }
    protected override IEnumerator BuildWindow(VisualElement root) {
        InitWindow(root);

        yield return new WaitForEndOfFrame();

        userInputField = (TextField) GetElementById("UserInputField");
        userInputField.AddManipulator(new BlinkingCursorManipulator(userInputField));

       

        Button createButton = (Button) GetElementById("CreateButton");
        createButton.AddManipulator(new ButtonClickSoundManipulator(createButton));
        createButton.RegisterCallback<ClickEvent>(evt => CreateButtonPressed());

        Button previousButton = (Button)GetElementById("PreviousButton");
        previousButton.AddManipulator(new ButtonClickSoundManipulator(previousButton));
        previousButton.RegisterCallback<ClickEvent>(evt => PreviousButtonPressed());

        VisualElement charDetailWindow = GetElementById("CharCreationDetailWindow");

        pawnRotateWindow = GetElementById("CharacterRotateWindow");
        HideRotatePawnWindow();
        labelError = (Label)GetElementById("LabelError");

        Button pawnRotateLeftButton = pawnRotateWindow.Q<Button>("TurnLeftButton");
        Button pawnRotateRightButton = pawnRotateWindow.Q<Button>("TurnRightButton");
        pawnZoominButton = pawnRotateWindow.Q<Button>("ZoomButton");

        pawnRotateLeftButton.AddManipulator(new ButtonClickSoundManipulator(pawnRotateLeftButton));
        pawnRotateRightButton.AddManipulator(new ButtonClickSoundManipulator(pawnRotateRightButton));
        pawnZoominButton.AddManipulator(new ButtonClickSoundManipulator(pawnZoominButton));

        pawnRotateLeftButton.RegisterCallback<PointerDownEvent>((evt) => {
            IncomingPacketActions.Creator.RotatePawn(true);
        }, TrickleDown.TrickleDown);

        pawnRotateRightButton.RegisterCallback<PointerDownEvent>((evt) => {
            IncomingPacketActions.Creator.RotatePawn(false);
        }, TrickleDown.TrickleDown);

        pawnRotateLeftButton.RegisterCallback<PointerUpEvent>((evt) => {
            IncomingPacketActions.Creator.StopRotatingPawn();
        });

        pawnRotateRightButton.RegisterCallback<PointerUpEvent>((evt) => {
            IncomingPacketActions.Creator.StopRotatingPawn();
        });

        pawnZoominButton.RegisterCallback<ClickEvent>((evt) => {
            ToggleZoomin(false);
        });

        labelError.text = string.Empty;
        VisualElement raceInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement classInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement genderInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement hairstyleInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement hairColorInput = _arrowInputTemplate.Instantiate()[0];
        VisualElement faceInput = _arrowInputTemplate.Instantiate()[0];


        hairstyleManipulator = new ArrowInputManipulator(hairstyleInput, "Hairstyle", new string[] { "Type A", "Type B", "Type C", "Type D", "Type E" }, -1, (index, value) => {
            if (IncomingPacketActions.Creator.PawnIndex == -1) {
                hairstyleManipulator.ClearInput();
                return;
            }
            CharacterRaceAnimation race = IncomingPacketActions.Creator.GetRaceAnimator(IncomingPacketActions.Creator.PawnIndex);
            RefreshHair(race, hairColorManipulator.Value, hairstyleManipulator.Value);
            //RefreshFace(CharacterRaceAnimation.FFighter, faceManipulator.Value, hairColorManipulator.Value, hairstyleManipulator.Value);
        });
        hairstyleInput.AddManipulator(hairstyleManipulator);

        hairColorManipulator = new ArrowInputManipulator(hairColorInput, "Hair Color", new string[] { "Type A", "Type B", "Type C", "Type D" }, -1, (index, value) => {
            if (IncomingPacketActions.Creator.PawnIndex == -1) {
                hairColorManipulator.ClearInput();
                return;
            }
            CharacterRaceAnimation race = IncomingPacketActions.Creator.GetRaceAnimator(IncomingPacketActions.Creator.PawnIndex);
            RefreshHair(race, hairColorManipulator.Value, hairstyleManipulator.Value);
        });
        hairColorInput.AddManipulator(hairColorManipulator);

        faceManipulator = new ArrowInputManipulator(faceInput, "Face", new string[] { "Type A", "Type B", "Type C" }, -1, (index, value) => {
            if(IncomingPacketActions.Creator.PawnIndex == -1) {
                faceManipulator.ClearInput();
                return;
            }
            CharacterRaceAnimation race = IncomingPacketActions.Creator.GetRaceAnimator(IncomingPacketActions.Creator.PawnIndex);
            RefreshFace(race, faceManipulator.Value);
            //Debug.Log("Face Change");
        });
        faceInput.AddManipulator(faceManipulator);

        genderManipulator = new ArrowInputManipulator(genderInput, "Gender", new string[] { "Male", "Female" }, -1, (index, value) => {
            if (classManipulator.Value == "") {
                genderManipulator.ClearInput();
                return;
            }

            Camera cam = IncomingPacketActions.LoginCamera.SelectGenderCamera(raceManipulator.Value, classManipulator.Value, value);
            if (cam != null) {
                IncomingPacketActions.LoginCamera.SwitchCamera(cam);
            }

            hairstyleManipulator.ResetInput();
            hairColorManipulator.ResetInput();
            faceManipulator.ResetInput();

            ShowRotatePawnWindow();
            IncomingPacketActions.Creator.ResetPawnSelection();
            IncomingPacketActions.Creator.SelectPawn(raceManipulator.Value, classManipulator.Value, value);
            
        });
        genderInput.AddManipulator(genderManipulator);

        classManipulator = new ArrowInputManipulator(classInput, "Class", new string[] { "Fighter", "Mystic" }, -1, (index, value) => {
            if(raceManipulator.Value == "Dwarf" && value == "Mystic") {
                classManipulator.ResetInput();
                return;
            }

            if (raceManipulator.Value == "") {
                classManipulator.ClearInput();
                return;
            }

            Camera cam = IncomingPacketActions.LoginCamera.SelectClassCamera(raceManipulator.Value, value);
            if (cam != null) {
                IncomingPacketActions.LoginCamera.SwitchCamera(cam);
            }

            genderManipulator.ClearInput();
            hairstyleManipulator.ClearInput();
            hairColorManipulator.ClearInput();
            faceManipulator.ClearInput();

            HideRotatePawnWindow();
            IncomingPacketActions.Creator.ResetPawnSelection();
            //IncomingPacketActions.Creator.SpawnPawnWithId(currentPawnIndex);
        });
        classInput.AddManipulator(classManipulator);

        raceManipulator = new ArrowInputManipulator(raceInput, "Race", new string[] { "Human", "Elf", "Dark Elf", "Orc", "Dwarf" }, -1, (index, value) => {
            IncomingPacketActions.LoginCamera.SwitchCamera(value);
            classManipulator.ClearInput();
            genderManipulator.ClearInput();
            hairstyleManipulator.ClearInput();
            hairColorManipulator.ClearInput();
            faceManipulator.ClearInput();

            HideRotatePawnWindow();
            IncomingPacketActions.Creator.ResetPawnSelection();
 
        });
        raceInput.AddManipulator(raceManipulator);

        raceManipulator.ClearInput();

        charDetailWindow.Add(raceInput);
        charDetailWindow.Add(classInput);
        charDetailWindow.Add(genderInput);
        charDetailWindow.Add(hairstyleInput);
        charDetailWindow.Add(hairColorInput);
        charDetailWindow.Add(faceInput);
    }

    private void RefreshFace(CharacterRaceAnimation raceId , string face)
    {
        byte iFace = ConvertType.ConvertTypeToByte(face);
   

        IncomingPacketActions.Creator.ReBuildFace(raceId, iFace);
    }

    private void RefreshHair(CharacterRaceAnimation raceId,  string hairColor, string hairStyle)
    {
        //byte iFace = ConvertType.ConvertTypeToByte(face);
        byte typeHairColor = ConvertType.ConvertTypeToByte(hairColor);
        byte typeHairStyle = ConvertType.ConvertTypeToByte(hairStyle);

        IncomingPacketActions.Creator.ReBuildHair(raceId,  typeHairColor , typeHairStyle);
    }

    public void Init()
    {
        if (!isInit)
        {
            isInit = true;
            IncomingPacketActions.Creator.SpawnAllCharCreatePawns();
        }
    }

    public void SetlabelError(string error)
    {
        labelError.text = error;
    }

    public bool AutoCreate(string name)
    {
        if (string.IsNullOrEmpty(name) || _playerTemplates == null || _playerTemplates.Count == 0)
        {
            return false;
        }

        var sendPaket = new CharacterCreateCommand(
            _playerTemplates, "Fighter", "Male", "Type A", "Type A", "Type A", "Human", name);
        GameClient game = _login != null && _login.Game != null ? _login.Game : IncomingPacketActions.Game;
        if (game == null)
        {
            return false;
        }

        game.Send(sendPaket);
        return true;
    }
    private void CreateButtonPressed()
    {

        // Debug.Log("event create button");

        string class1 = classManipulator.Value;
        string sex = genderManipulator.Value;
        string hairStyle = hairstyleManipulator.Value;
        string hairColor = hairColorManipulator.Value;
        string face = faceManipulator.Value;
        string race = raceManipulator.Value;
        string name = userInputField.value;

        var sendPaket = new CharacterCreateCommand(_playerTemplates , class1, sex , hairColor , hairStyle , face , race , name);
        GameClient game = _login != null && _login.Game != null ? _login.Game : IncomingPacketActions.Game;
        game.Send(sendPaket);
        //Debug.Log("Button click ButtonPressed");
        //Debug.Log("");
    }

    public void Clear()
    {
        classManipulator.ClearInput();
        genderManipulator.ClearInput();
        hairstyleManipulator.ClearInput();
        hairColorManipulator.ClearInput();
        faceManipulator.ClearInput();
        raceManipulator.ClearInput();
        userInputField.value = "";
        SetlabelError("");
    }

    private void PreviousButtonPressed() {
        classManipulator.ClearInput();
        genderManipulator.ClearInput();
        hairstyleManipulator.ClearInput();
        hairColorManipulator.ClearInput();
        faceManipulator.ClearInput();
        raceManipulator.ClearInput();
        userInputField.value = "";
        SetlabelError("");
        GameManager manager = _login != null && _login.Manager != null ? _login.Manager : IncomingPacketActions.Manager;
        manager.OnAuthAllowed();
    }

    private void ShowRotatePawnWindow() {
        pawnRotateWindow.style.display = DisplayStyle.Flex;

        if (pawnZoominButton.ClassListContains("toggle")) {
            pawnZoominButton.RemoveFromClassList("toggle");
        }
    }

    private void HideRotatePawnWindow() {
        pawnRotateWindow.style.display = DisplayStyle.None;
    }

    private void ToggleZoomin(bool removeOnly) {
        if(pawnZoominButton.ClassListContains("toggle")) {
            IncomingPacketActions.LoginCamera.ZoomOut();

            pawnZoominButton.RemoveFromClassList("toggle");
        } else {

            IncomingPacketActions.LoginCamera.ZoomIn();

            pawnZoominButton.AddToClassList("toggle");
        }
    }
}