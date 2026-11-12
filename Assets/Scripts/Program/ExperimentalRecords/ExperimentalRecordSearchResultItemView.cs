using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ExperimentalRecordSearchResultItemView : MonoBehaviour
{
    [SerializeField] private Button button = null;
    [SerializeField] private TMP_Text titleText = null;
    [SerializeField] private TMP_Text researcherText = null;
    [SerializeField] private TMP_Text subjectText = null;
    [SerializeField] private TMP_Text registeredAtText = null;
    [SerializeField] private TMP_Text viewCountText = null;
    [SerializeField] private CanvasGroup canvasGroup = null;

    private UnityAction clickHandler;

    private void OnDestroy()
    {
        ClearClickHandler();
    }

    public void Bind(
        ExperimentalRecordSO record,
        string title,
        string researcher,
        string subject,
        string registeredAt,
        string viewCount,
        Action<ExperimentalRecordSO> onSelected)
    {
        CacheReferences();

        if (titleText != null)
            titleText.text = title ?? string.Empty;

        if (researcherText != null)
            researcherText.text = researcher ?? string.Empty;

        if (subjectText != null)
            subjectText.text = subject ?? string.Empty;

        if (registeredAtText != null)
            registeredAtText.text = registeredAt ?? string.Empty;

        if (viewCountText != null)
            viewCountText.text = viewCount ?? string.Empty;

        ClearClickHandler();

        if (button == null || record == null || onSelected == null)
            return;

        clickHandler = () => onSelected(record);
        button.onClick.AddListener(clickHandler);
    }

    public void SetRevealVisible(bool visible)
    {
        CanvasGroup group = EnsureCanvasGroup();
        if (group == null)
            return;

        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    private CanvasGroup EnsureCanvasGroup()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        return canvasGroup;
    }

    private void CacheReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (titleText == null)
            titleText = FindChildText("TitleText", "Title");

        if (researcherText == null)
            researcherText = FindChildText("ResearcherText", "Researcher");

        if (subjectText == null)
            subjectText = FindChildText("SubjectText", "Subject", "Metadata");

        if (registeredAtText == null)
            registeredAtText = FindChildText("RegisteredAtText", "RegisteredAt");

        if (viewCountText == null)
            viewCountText = FindChildText("ViewCountText", "ViewCount");
    }

    private TMP_Text FindChildText(params string[] childNames)
    {
        for (int i = 0; i < childNames.Length; i++)
        {
            Transform child = FindChild(transform, childNames[i]);
            if (child == null)
                continue;

            TMP_Text text = child.GetComponent<TMP_Text>();
            if (text != null)
                return text;
        }

        return null;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root == null)
            return null;

        if (string.Equals(root.name, childName, StringComparison.Ordinal))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), childName);
            if (result != null)
                return result;
        }

        return null;
    }

    private void ClearClickHandler()
    {
        if (button != null && clickHandler != null)
            button.onClick.RemoveListener(clickHandler);

        clickHandler = null;
    }
}
