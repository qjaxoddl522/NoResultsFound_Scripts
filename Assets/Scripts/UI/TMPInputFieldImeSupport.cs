using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_InputField))]
public sealed class TMPInputFieldImeSupport : MonoBehaviour, ISelectHandler, IDeselectHandler
{
    private static TMPInputFieldImeSupport activeOwner;
    private static BaseInputModule activeInputModule;
    private static BaseInput previousInputOverride;
    private static InputSystemImeInputBridge activeBridge;

    private TMP_InputField inputField;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeOwner = null;
        activeInputModule = null;
        previousInputOverride = null;
        activeBridge = null;
    }

    public static TMPInputFieldImeSupport Ensure(TMP_InputField field)
    {
        if (field == null)
            return null;

        TMPInputFieldImeSupport support = field.GetComponent<TMPInputFieldImeSupport>();
        if (support == null)
            support = field.gameObject.AddComponent<TMPInputFieldImeSupport>();

        return support;
    }

    public static void EnsureAllLoadedFields()
    {
        TMP_InputField[] fields = Resources.FindObjectsOfTypeAll<TMP_InputField>();
        for (int i = 0; i < fields.Length; i++)
        {
            TMP_InputField field = fields[i];
            if (field == null
                || field.gameObject == null
                || !field.gameObject.scene.IsValid()
                || !field.gameObject.scene.isLoaded)
            {
                continue;
            }

            Ensure(field);
        }
    }

    public static void RestoreSystemIme()
    {
        if (OSFolderPasswordKeyboardInput.IsImeSuppressed
            || !Application.isFocused
            || FindFocusedField() == null)
        {
            return;
        }

        try
        {
            Input.imeCompositionMode = IMECompositionMode.Auto;
        }
        catch (InvalidOperationException)
        {
        }

        Keyboard.current?.SetIMEEnabled(true);
    }

    internal static void SuspendActiveInput()
    {
        CommitActiveComposition();
        activeBridge?.EndInput();
    }

    public static bool CommitActiveComposition()
    {
        return activeOwner != null
            && activeOwner.CommitCompositionToInputField();
    }

    public static void RefreshFocusedField()
    {
        TMP_InputField focusedField = FindFocusedField();
        if (focusedField == null)
            return;

        RestoreSystemIme();

        TMPInputFieldImeSupport support = Ensure(focusedField);
        support?.RefreshImeInput();
    }

    private void Awake()
    {
        inputField = GetComponent<TMP_InputField>();
    }

    private void OnEnable()
    {
        if (inputField == null)
            inputField = GetComponent<TMP_InputField>();

        if (inputField != null && inputField.isFocused)
            BeginImeInput();
    }

    private void OnDisable()
    {
        CommitCompositionToInputField();
        EndImeInput();
    }

    public void OnSelect(BaseEventData eventData)
    {
        BeginImeInput();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        CommitCompositionToInputField();
        EndImeInput();
    }

    internal void RefreshImeInput()
    {
        if (inputField == null)
            inputField = GetComponent<TMP_InputField>();

        if (inputField == null
            || inputField.readOnly
            || !inputField.isActiveAndEnabled
            || !inputField.isFocused)
        {
            return;
        }

        BeginImeInput();
    }

    private void BeginImeInput()
    {
        if (inputField == null || inputField.readOnly)
            return;

        BaseInputModule inputModule = EventSystem.current != null
            ? EventSystem.current.currentInputModule
            : null;
        if (inputModule == null)
            return;

        if (activeOwner != null && activeOwner != this)
        {
            activeOwner.CommitCompositionToInputField();
            activeOwner.EndImeInput();
        }

        if (activeOwner != this || activeInputModule != inputModule)
        {
            RestorePreviousInputOverride();

            activeOwner = this;
            activeInputModule = inputModule;
            previousInputOverride = inputModule.inputOverride;
            activeBridge = inputModule.GetComponent<InputSystemImeInputBridge>();
            if (activeBridge == null)
                activeBridge = inputModule.gameObject.AddComponent<InputSystemImeInputBridge>();

            inputModule.inputOverride = activeBridge;
        }

        activeBridge.BeginInput();
    }

    private void EndImeInput()
    {
        if (activeOwner != this)
            return;

        if (activeBridge != null)
            activeBridge.EndInput();

        RestorePreviousInputOverride();
    }

    private bool CommitCompositionToInputField()
    {
        if (activeOwner != null && activeOwner != this)
            return false;

        if (inputField == null)
            inputField = GetComponent<TMP_InputField>();

        if (inputField == null || inputField.readOnly)
            return false;

        string composition = activeBridge != null
            ? activeBridge.CompositionForManualCommit
            : GetLegacyCompositionString();
        if (string.IsNullOrEmpty(composition))
            return false;

        string currentText = inputField.text ?? string.Empty;
        int insertionIndex = Mathf.Clamp(
            inputField.stringPosition - composition.Length,
            0,
            currentText.Length);

        string committedComposition = ClampToCharacterLimit(
            inputField,
            currentText,
            composition);

        ClearActiveCompositionForManualCommit();

        if (string.IsNullOrEmpty(committedComposition))
        {
            inputField.ForceLabelUpdate();
            return true;
        }

        string nextText = currentText.Insert(insertionIndex, committedComposition);
        int nextPosition = insertionIndex + committedComposition.Length;
        inputField.text = nextText;
        inputField.stringPosition = nextPosition;
        inputField.selectionStringAnchorPosition = nextPosition;
        inputField.selectionStringFocusPosition = nextPosition;
        inputField.ForceLabelUpdate();
        return true;
    }

    private static string ClampToCharacterLimit(
        TMP_InputField field,
        string currentText,
        string composition)
    {
        if (field == null || field.characterLimit <= 0)
            return composition;

        int remaining = field.characterLimit - (currentText != null ? currentText.Length : 0);
        if (remaining <= 0)
            return string.Empty;

        return composition.Length <= remaining
            ? composition
            : composition.Substring(0, remaining);
    }

    private static void ClearActiveCompositionForManualCommit()
    {
        if (activeBridge != null)
        {
            activeBridge.ClearComposition();
            return;
        }

        try
        {
            Input.imeCompositionMode = IMECompositionMode.Off;
        }
        catch (InvalidOperationException)
        {
        }

        Keyboard.current?.SetIMEEnabled(false);
    }

    private static string GetLegacyCompositionString()
    {
        try
        {
            return Input.compositionString ?? string.Empty;
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
    }

    private static void RestorePreviousInputOverride()
    {
        if (activeInputModule != null && activeInputModule.inputOverride == activeBridge)
            activeInputModule.inputOverride = previousInputOverride;

        activeOwner = null;
        activeInputModule = null;
        previousInputOverride = null;
        activeBridge = null;
    }

    private static TMP_InputField FindFocusedField()
    {
        if (!Application.isFocused)
            return null;

        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;
        TMP_InputField selectedField = selected != null
            ? selected.GetComponent<TMP_InputField>() ?? selected.GetComponentInParent<TMP_InputField>()
            : null;
        if (IsFocusedInputField(selectedField))
            return selectedField;

        TMP_InputField[] fields = Resources.FindObjectsOfTypeAll<TMP_InputField>();
        for (int i = 0; i < fields.Length; i++)
        {
            TMP_InputField field = fields[i];
            if (IsFocusedInputField(field))
                return field;
        }

        return null;
    }

    private static bool IsFocusedInputField(TMP_InputField field)
    {
        return field != null
            && field.isActiveAndEnabled
            && field.isFocused
            && !field.readOnly
            && field.gameObject.scene.IsValid()
            && field.gameObject.scene.isLoaded;
    }

}

[DefaultExecutionOrder(31900)]
internal sealed class TMPInputFieldImeCoordinator : MonoBehaviour
{
    private static TMPInputFieldImeCoordinator instance;

    private Coroutine refreshRoutine;
    private GameObject lastSelectedObject;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
            return;

        GameObject host = new GameObject(nameof(TMPInputFieldImeCoordinator));
        DontDestroyOnLoad(host);
        instance = host.AddComponent<TMPInputFieldImeCoordinator>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private IEnumerator Start()
    {
        yield return LocalizationSettings.InitializationOperation;
        ScheduleRefresh();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        if (refreshRoutine != null)
            StopCoroutine(refreshRoutine);

        refreshRoutine = null;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Update()
    {
        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;
        if (selected == lastSelectedObject)
            return;

        lastSelectedObject = selected;
        if (selected == null)
            return;

        TMP_InputField field = selected.GetComponent<TMP_InputField>()
            ?? selected.GetComponentInParent<TMP_InputField>();
        if (field == null || field.readOnly)
            return;

        TMPInputFieldImeSupport support = TMPInputFieldImeSupport.Ensure(field);
        support?.RefreshImeInput();
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        ScheduleRefresh();
    }

    private void HandleSceneLoaded(Scene _, LoadSceneMode __)
    {
        ScheduleRefresh();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            TMPInputFieldImeSupport.SuspendActiveInput();
            return;
        }

        TMPInputFieldImeSupport.RefreshFocusedField();
        lastSelectedObject = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;
    }

    private void ScheduleRefresh()
    {
        if (!isActiveAndEnabled || refreshRoutine != null)
            return;

        refreshRoutine = StartCoroutine(RefreshNextFrame());
    }

    private IEnumerator RefreshNextFrame()
    {
        yield return null;

        TMPInputFieldImeSupport.EnsureAllLoadedFields();
        TMPInputFieldImeSupport.RefreshFocusedField();
        lastSelectedObject = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;
        refreshRoutine = null;
    }
}

[DisallowMultipleComponent]
internal sealed class InputSystemImeInputBridge : BaseInput
{
    private Keyboard keyboard;
    private string currentComposition = string.Empty;
    private IMECompositionMode currentMode = IMECompositionMode.Auto;
    private Vector2 currentCursorPosition;
    private bool inputActive;
    private bool imeEnabledForSession;
    private bool cursorPositionApplied;
    private Vector2 appliedCursorPosition;
    private int acceptCompositionAfterFrame = -1;

    internal string CompositionForManualCommit => compositionString;

    public override string compositionString
    {
        get
        {
            RefreshKeyboard();
            if (keyboard != null)
                return currentComposition;

            try
            {
                return Input.compositionString ?? string.Empty;
            }
            catch (InvalidOperationException)
            {
                return string.Empty;
            }
        }
    }

    public override IMECompositionMode imeCompositionMode
    {
        get => currentMode;
        set
        {
            if (currentMode == value)
                return;

            currentMode = value;
            ApplyLegacyCompositionMode(value);
            if (inputActive
                && value != IMECompositionMode.Off
                && !imeEnabledForSession
                && !OSFolderPasswordKeyboardInput.IsImeSuppressed)
            {
                SetInputSystemImeEnabled(true);
                imeEnabledForSession = true;
            }
        }
    }

    public override Vector2 compositionCursorPos
    {
        get => currentCursorPosition;
        set
        {
            currentCursorPosition = value;
            RefreshKeyboard();

            if (cursorPositionApplied
                && (appliedCursorPosition - value).sqrMagnitude < 0.01f)
            {
                return;
            }

            if (keyboard != null)
                keyboard.SetIMECursorPosition(value);

            ApplyLegacyCursorPosition(value);

            appliedCursorPosition = value;
            cursorPositionApplied = true;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        RefreshKeyboard();
    }

    protected override void OnDisable()
    {
        EndInput();
        DetachKeyboard();
        base.OnDisable();
    }

    public void BeginInput()
    {
        if (inputActive)
            return;

        inputActive = true;
        RefreshKeyboard();
        ClearComposition();

        currentMode = IMECompositionMode.On;
        acceptCompositionAfterFrame = Time.frameCount;
        ApplyLegacyCompositionMode(currentMode);
        if (!OSFolderPasswordKeyboardInput.IsImeSuppressed)
        {
            SetInputSystemImeEnabled(true);
            imeEnabledForSession = true;
        }
    }

    public void EndInput()
    {
        if (!inputActive)
            return;

        inputActive = false;
        ClearComposition();
    }

    public void ClearComposition()
    {
        currentComposition = string.Empty;
        currentMode = IMECompositionMode.Off;
        acceptCompositionAfterFrame = Time.frameCount;
        cursorPositionApplied = false;
        SetInputSystemImeEnabled(false);
        imeEnabledForSession = false;
        ApplyLegacyCompositionMode(currentMode);
    }

    private void RefreshKeyboard()
    {
        Keyboard currentKeyboard = Keyboard.current;
        if (keyboard == currentKeyboard)
            return;

        DetachKeyboard();
        keyboard = currentKeyboard;
        if (keyboard != null)
            keyboard.onIMECompositionChange += HandleCompositionChanged;

        imeEnabledForSession = false;
        cursorPositionApplied = false;
    }

    private void DetachKeyboard()
    {
        if (keyboard != null)
            keyboard.onIMECompositionChange -= HandleCompositionChanged;

        keyboard = null;
        currentComposition = string.Empty;
        imeEnabledForSession = false;
        cursorPositionApplied = false;
    }

    private void HandleCompositionChanged(IMECompositionString composition)
    {
        if (!inputActive
            || !Application.isFocused
            || Time.frameCount <= acceptCompositionAfterFrame)
        {
            currentComposition = string.Empty;
            return;
        }

        currentComposition = composition.ToString();
    }

    private void SetInputSystemImeEnabled(bool enabled)
    {
        RefreshKeyboard();
        keyboard?.SetIMEEnabled(enabled);
    }

    private static void ApplyLegacyCompositionMode(IMECompositionMode mode)
    {
        try
        {
            Input.imeCompositionMode = mode;
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static void ApplyLegacyCursorPosition(Vector2 position)
    {
        try
        {
            Input.compositionCursorPos = position;
        }
        catch (InvalidOperationException)
        {
        }
    }
}
