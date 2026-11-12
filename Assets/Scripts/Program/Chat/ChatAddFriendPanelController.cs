using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ChatAddFriendPanelController : MonoBehaviour
{
    [SerializeField] private ChatProfileDatabaseSO profileDatabase;
    [SerializeField] private TMP_InputField idInputField;
    [SerializeField] private Button searchButton;
    [SerializeField] private Button addButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text noResultText;
    [SerializeField] private TMP_Text addedText;
    [SerializeField] private GameObject resultRoot;
    [SerializeField, Min(0.01f)] private float addedTextAnimationDuration = 0.8f;
    [SerializeField] private float addedTextMoveDistance = 36f;

    private ChatProfileSO selectedProfile;
    private RectTransform addedTextRect;
    private Vector2 addedTextStartPosition;
    private Color addedTextStartColor = Color.white;
    private Coroutine addedTextRoutine;
    private ChatConversationController conversationController;
    private bool hasAddedTextStartState;

    public event Action CloseRequested;

    private void Awake()
    {
        CacheReferences();
        BindButtons();
        ResetView();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        CacheReferences();
        BindButtons();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        UnbindButtons();
    }

    public void Configure(ChatProfileDatabaseSO nextProfileDatabase)
    {
        profileDatabase = nextProfileDatabase;
    }

    public void Open()
    {
        gameObject.SetActive(true);
        ResetView();

        if (idInputField != null)
            idInputField.ActivateInputField();
    }

    public void Close()
    {
        Close(true);
    }

    public void CloseWithoutNotify()
    {
        Close(false);
    }

    private void Close(bool notify)
    {
        ResetView();
        gameObject.SetActive(false);

        if (notify)
            CloseRequested?.Invoke();
    }

    public void Search()
    {
        CacheReferences();
        selectedProfile = null;

        bool found = profileDatabase != null
            && idInputField != null
            && profileDatabase.TryFindByFriendId(idInputField.text, out selectedProfile);

        if (!found)
        {
            ApplyNoResult();
            return;
        }

        ApplyResult(selectedProfile);
    }

    public void AddSelectedFriend()
    {
        if (selectedProfile == null)
            return;

        bool added = ChatRuntime.AddFriend(selectedProfile);
        SetAddButtonInteractable(false);

        if (added)
            NotifyFriendAdded(selectedProfile);
    }

    private void ResetView()
    {
        selectedProfile = null;
        StopAddedTextFeedback();

        if (idInputField != null)
            idInputField.SetTextWithoutNotify(string.Empty);

        if (nameText != null)
            nameText.text = string.Empty;

        SetResultVisible(false);
        SetNoResultVisible(false);
        SetAddButtonInteractable(false);
    }

    private void ApplyResult(ChatProfileSO profile)
    {
        if (nameText != null)
            nameText.text = profile != null ? profile.DisplayName : string.Empty;

        SetResultVisible(true);
        SetNoResultVisible(false);
        SetAddButtonInteractable(profile != null && !ChatRuntime.IsFriend(profile));
    }

    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (selectedProfile != null)
            ApplyResult(selectedProfile);
    }

    private void ApplyNoResult()
    {
        if (nameText != null)
            nameText.text = string.Empty;

        SetResultVisible(false);
        SetNoResultVisible(true);
        SetAddButtonInteractable(false);
    }

    private void SetResultVisible(bool visible)
    {
        if (resultRoot != null)
        {
            resultRoot.SetActive(visible);
            return;
        }

        if (nameText != null)
            nameText.gameObject.SetActive(visible);
    }

    private void SetNoResultVisible(bool visible)
    {
        if (noResultText != null)
            noResultText.gameObject.SetActive(visible);
    }

    private void SetAddButtonInteractable(bool interactable)
    {
        if (addButton != null)
            addButton.interactable = interactable;
    }

    private void PlayAddedTextFeedback()
    {
        CacheAddedTextStartState();

        if (addedText == null || addedTextRect == null)
            return;

        if (addedTextRoutine != null)
            StopCoroutine(addedTextRoutine);

        addedTextRoutine = StartCoroutine(AnimateAddedText());
    }

    private IEnumerator AnimateAddedText()
    {
        addedText.gameObject.SetActive(true);
        addedTextRect.anchoredPosition = addedTextStartPosition;
        SetAddedTextAlpha(1f);

        float duration = Mathf.Max(0.01f, addedTextAnimationDuration);
        const int stepCount = 5;
        float stepDelay = duration / stepCount;

        for (int step = 1; step <= stepCount; step++)
        {
            yield return new WaitForSecondsRealtime(stepDelay);
            float t = step / (float)stepCount;
            float eased = 1f - Mathf.Pow(1f - t, 2f);

            addedTextRect.anchoredPosition = addedTextStartPosition + Vector2.up * (addedTextMoveDistance * eased);
            SetAddedTextAlpha(1f - t);
        }

        addedText.gameObject.SetActive(false);
        addedTextRect.anchoredPosition = addedTextStartPosition;
        SetAddedTextAlpha(0f);
        addedTextRoutine = null;
    }

    private void NotifyFriendAdded(ChatProfileSO profile)
    {
        if (conversationController == null)
            conversationController = GetComponentInParent<ChatConversationController>(true);

        conversationController?.OpenAddedFriendConversation(profile);
    }

    private void StopAddedTextFeedback()
    {
        CacheAddedTextStartState();

        if (addedTextRoutine != null)
        {
            StopCoroutine(addedTextRoutine);
            addedTextRoutine = null;
        }

        if (addedText != null)
        {
            addedText.gameObject.SetActive(false);
            SetAddedTextAlpha(0f);
        }

        if (addedTextRect != null)
            addedTextRect.anchoredPosition = addedTextStartPosition;
    }

    private void CacheAddedTextStartState()
    {
        if (addedText == null)
            return;

        if (addedTextRect == null)
            addedTextRect = addedText.transform as RectTransform;

        if (hasAddedTextStartState || addedTextRect == null)
            return;

        addedTextStartPosition = addedTextRect.anchoredPosition;
        addedTextStartColor = addedText.color;
        hasAddedTextStartState = true;
    }

    private void SetAddedTextAlpha(float alpha)
    {
        if (addedText == null)
            return;

        Color color = addedTextStartColor;
        color.a = Mathf.Clamp01(alpha);
        addedText.color = color;
    }

    private void BindButtons()
    {
        if (searchButton != null)
        {
            searchButton.onClick.RemoveListener(Search);
            searchButton.onClick.AddListener(Search);
        }

        if (addButton != null)
        {
            addButton.onClick.RemoveListener(AddSelectedFriend);
            addButton.onClick.AddListener(AddSelectedFriend);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
        }

        if (idInputField != null)
        {
            idInputField.onSubmit.RemoveListener(HandleSubmit);
            idInputField.onSubmit.AddListener(HandleSubmit);
        }
    }

    private void UnbindButtons()
    {
        if (searchButton != null)
            searchButton.onClick.RemoveListener(Search);

        if (addButton != null)
            addButton.onClick.RemoveListener(AddSelectedFriend);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);

        if (idInputField != null)
            idInputField.onSubmit.RemoveListener(HandleSubmit);
    }

    private void HandleSubmit(string value)
    {
        Search();
    }

    private void CacheReferences()
    {
        if (idInputField == null)
            idInputField = FindChildComponent<TMP_InputField>("IDInputField");

        if (searchButton == null)
            searchButton = FindChildComponent<Button>("SearchBtn");

        if (addButton == null)
            addButton = FindChildComponent<Button>("AddBtn");

        if (closeButton == null)
            closeButton = FindChildComponent<Button>("CloseBtn");

        if (closeButton == null)
            closeButton = EnsureChildButton("CloseBtn");

        if (nameText == null)
            nameText = FindChildComponent<TMP_Text>("NameText");

        if (noResultText == null)
            noResultText = FindChildComponent<TMP_Text>("NoResultText");

        if (addedText == null)
            addedText = FindChildComponent<TMP_Text>("AddedText");

        if (conversationController == null)
            conversationController = GetComponentInParent<ChatConversationController>(true);

        CacheAddedTextStartState();

        if (resultRoot == null && nameText != null && nameText.transform.parent != transform)
            resultRoot = nameText.transform.parent.gameObject;
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform child = FindChildByName(transform, childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private Button EnsureChildButton(string childName)
    {
        Transform child = FindChildByName(transform, childName);
        if (child == null)
            return null;

        Button button = child.GetComponent<Button>();
        if (button != null)
            return button;

        button = child.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        if (button.targetGraphic == null)
            button.targetGraphic = child.GetComponent<Graphic>();

        return button;
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChildByName(root.GetChild(i), childName);
            if (result != null)
                return result;
        }

        return null;
    }
}
