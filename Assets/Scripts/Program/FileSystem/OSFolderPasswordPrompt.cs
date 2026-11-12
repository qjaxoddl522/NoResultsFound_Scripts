using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class OSFolderPasswordPrompt : MonoBehaviour
{
    [SerializeField] private GameObject popupRoot;
    [SerializeField] private TMP_Text titleLabel;
    [SerializeField] private TMP_Text messageLabel;
    [SerializeField] private TMP_Text hintLabel;
    [SerializeField] private TMP_Text errorLabel;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button cancelButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button backgroundButton;
    [SerializeField] private Vector2 minimumPopupSize = new Vector2(320f, 220f);

    private OSFolderLockSO activeLock;
    private Action successCallback;
    private Action cancelCallback;
    private Coroutine focusCoroutine;
    private OSFolderPasswordKeyboardInput keyboardInput;
    private bool isOpen;

    private void Awake()
    {
        CacheReferences();
        ConfigureInput();
        HidePopup();
    }

    private void OnEnable()
    {
        CacheReferences();
        ConfigureInput();
        BindButtons();
    }

    private void OnDisable()
    {
        UnbindButtons();
        StopFocusCoroutine();
        keyboardInput?.EndCapture();
    }

    private void Update()
    {
        if (isOpen && keyboardInput != null && keyboardInput.ProcessInput())
            TryConfirm();
    }

    public bool Open(OSFolderLockSO lockDefinition, Action onSuccess, Action onCancel = null)
    {
        if (lockDefinition == null)
            return false;

        CacheReferences();
        ConfigureInput();

        if (!HasRequiredReferences())
        {
            Debug.LogWarning("Folder password prompt is missing Popup Root or Password Input.", this);
            return false;
        }

        activeLock = lockDefinition;
        successCallback = onSuccess;
        cancelCallback = onCancel;
        isOpen = true;

        ApplyText(lockDefinition);
        ClearInput();
        SetError(string.Empty);
        popupRoot.SetActive(true);
        EnsureMinimumPopupSize();
        popupRoot.transform.SetAsLastSibling();
        EnsureKeyboardInput();
        keyboardInput?.BeginCapture();
        BindButtons();
        FocusPasswordInput();
        return true;
    }

    public void Cancel()
    {
        Action callback = cancelCallback;
        HidePopup();
        callback?.Invoke();
    }

    public void TryConfirm()
    {
        if (!isOpen || activeLock == null)
            return;

        string enteredPassword = keyboardInput != null
            ? keyboardInput.CurrentValue
            : passwordInput != null ? passwordInput.text : string.Empty;
        if (activeLock.IsMatch(enteredPassword))
        {
            Action callback = successCallback;
            HidePopup();
            callback?.Invoke();
            return;
        }

        SetError(activeLock.ErrorText);
        ClearInput();
        FocusPasswordInput();
    }

    private void ApplyText(OSFolderLockSO lockDefinition)
    {
        if (titleLabel != null)
            titleLabel.text = lockDefinition.TitleText;

        if (messageLabel != null)
            messageLabel.text = lockDefinition.MessageText;

        if (hintLabel != null)
        {
            hintLabel.text = lockDefinition.HintText;
            hintLabel.gameObject.SetActive(!string.IsNullOrWhiteSpace(lockDefinition.HintText));
        }
    }

    private bool HasRequiredReferences()
    {
        return popupRoot != null && passwordInput != null;
    }

    private void HidePopup()
    {
        isOpen = false;
        activeLock = null;
        successCallback = null;
        cancelCallback = null;

        if (popupRoot != null)
            popupRoot.SetActive(false);

        keyboardInput?.EndCapture();
        StopFocusCoroutine();
    }

    private void ClearInput()
    {
        if (keyboardInput != null)
        {
            keyboardInput.Clear();
            return;
        }

        if (passwordInput == null)
            return;

        passwordInput.SetTextWithoutNotify(string.Empty);
        passwordInput.ForceLabelUpdate();
    }

    private void SetError(string message)
    {
        if (errorLabel == null)
            return;

        errorLabel.text = message;
        errorLabel.gameObject.SetActive(!string.IsNullOrWhiteSpace(message));
    }

    private void FocusPasswordInput()
    {
        if (passwordInput == null || !gameObject.activeInHierarchy)
            return;

        StopFocusCoroutine();
        focusCoroutine = StartCoroutine(FocusPasswordInputNextFrame());
    }

    private IEnumerator FocusPasswordInputNextFrame()
    {
        yield return null;

        if (passwordInput != null && popupRoot != null && popupRoot.activeInHierarchy)
        {
            passwordInput.ActivateInputField();
            int textLength = passwordInput.text != null ? passwordInput.text.Length : 0;
            passwordInput.caretPosition = textLength;
            passwordInput.selectionAnchorPosition = textLength;
            passwordInput.selectionFocusPosition = textLength;
            keyboardInput?.Focus();
        }

        focusCoroutine = null;
    }

    private void StopFocusCoroutine()
    {
        if (focusCoroutine == null)
            return;

        StopCoroutine(focusCoroutine);
        focusCoroutine = null;
    }

    private void ConfigureInput()
    {
        if (passwordInput == null)
            return;

        passwordInput.contentType = TMP_InputField.ContentType.Password;
        passwordInput.lineType = TMP_InputField.LineType.SingleLine;
        passwordInput.ForceLabelUpdate();

        EnsureKeyboardInput();
    }

    private void EnsureMinimumPopupSize()
    {
        Vector2 safeMinimumSize = new Vector2(
            Mathf.Max(1f, minimumPopupSize.x),
            Mathf.Max(1f, minimumPopupSize.y));

        RectTransform popupRect = popupRoot != null ? popupRoot.transform as RectTransform : null;
        SetMinimumRectSize(popupRect, safeMinimumSize);

        OSProgramWindow popupWindow = popupRoot != null
            ? popupRoot.GetComponentInChildren<OSProgramWindow>(true)
            : null;

        if (popupWindow == null)
            return;

        Vector2 windowMinimumSize = new Vector2(
            Mathf.Max(safeMinimumSize.x, popupWindow.MinimumSize.x),
            Mathf.Max(safeMinimumSize.y, popupWindow.MinimumSize.y));

        popupWindow.ResizeToSize(windowMinimumSize);
        SetMinimumRectSize(popupWindow.RectTransform, windowMinimumSize);
    }

    private static void SetMinimumRectSize(RectTransform rectTransform, Vector2 minimumSize)
    {
        if (rectTransform == null)
            return;

        Vector2 currentSize = rectTransform.rect.size;
        if (currentSize.x <= 0f)
            currentSize.x = rectTransform.sizeDelta.x;

        if (currentSize.y <= 0f)
            currentSize.y = rectTransform.sizeDelta.y;

        float width = Mathf.Max(currentSize.x, minimumSize.x);
        float height = Mathf.Max(currentSize.y, minimumSize.y);

        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    private void BindButtons()
    {
        UnbindButtons();

        if (confirmButton != null)
            confirmButton.onClick.AddListener(TryConfirm);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(Cancel);

        if (closeButton != null)
            closeButton.onClick.AddListener(Cancel);

        if (backgroundButton != null)
            backgroundButton.onClick.AddListener(Cancel);
    }

    private void UnbindButtons()
    {
        if (confirmButton != null)
            confirmButton.onClick.RemoveListener(TryConfirm);

        if (cancelButton != null)
            cancelButton.onClick.RemoveListener(Cancel);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(Cancel);

        if (backgroundButton != null)
            backgroundButton.onClick.RemoveListener(Cancel);
    }

    private void CacheReferences()
    {
        if (popupRoot == null)
            popupRoot = FindChild("LockedFolderPasswordPopup")?.gameObject;

        if (popupRoot == null)
            return;

        if (titleLabel == null)
            titleLabel = FindInPopup<TMP_Text>("TitleText", "TitleLabel");

        if (messageLabel == null)
            messageLabel = FindInPopup<TMP_Text>("MessageText", "MessageLabel");

        if (hintLabel == null)
            hintLabel = FindInPopup<TMP_Text>("HintText", "HintLabel");

        if (errorLabel == null)
            errorLabel = FindInPopup<TMP_Text>("ErrorText", "ErrorLabel");

        if (passwordInput == null)
            passwordInput = FindInPopup<TMP_InputField>("PasswordInput", "Input_Password");

        if (confirmButton == null)
            confirmButton = FindInPopup<Button>("ConfirmButton", "Btn_Confirm");

        if (cancelButton == null)
            cancelButton = FindInPopup<Button>("CancelButton", "Btn_Cancel");

        if (closeButton == null)
            closeButton = FindInPopup<Button>("CloseButton", "Btn_Close", "X");

        if (backgroundButton == null)
            backgroundButton = popupRoot.GetComponent<Button>();
    }

    private void EnsureKeyboardInput()
    {
        if (passwordInput == null)
            return;

        if (keyboardInput == null)
            keyboardInput = GetComponent<OSFolderPasswordKeyboardInput>();

        if (keyboardInput == null)
            keyboardInput = gameObject.AddComponent<OSFolderPasswordKeyboardInput>();

        keyboardInput.Configure(passwordInput);
    }

    private T FindInPopup<T>(params string[] childNames) where T : Component
    {
        if (popupRoot == null)
            return null;

        for (int i = 0; i < childNames.Length; i++)
        {
            Transform found = FindChild(popupRoot.transform, childNames[i]);
            if (found != null && found.TryGetComponent(out T component))
                return component;
        }

        return popupRoot.GetComponentInChildren<T>(true);
    }

    private Transform FindChild(string childName)
    {
        return FindChild(transform, childName);
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), childName);
            if (result != null)
                return result;
        }

        return null;
    }
}
