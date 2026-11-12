using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class WebArticlePage : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text categoryText;
    [SerializeField] private TMP_Text nicknameText;
    [SerializeField] private Transform searchTextRoot;

    private float minimumLayoutHeight;

    public string Title => GetText(titleText, "Title", "Text_Title");
    public string Category => GetText(categoryText, "Category", "Text_Category");
    public string Nickname => GetText(nicknameText, "Nickname", "Text_Nickname");

    private void Awake()
    {
        CacheReferences();
        CaptureMinimumLayoutHeight();
        EnableSelectableBodyTexts();
        RefreshLayoutHeight();
    }

    public string[] GetSearchableTexts()
    {
        Transform root = GetSearchTextRoot();
        if (root == null)
            return Array.Empty<string>();

        List<string> texts = new List<string>();

        TMP_Text[] tmpTexts = root.GetComponentsInChildren<TMP_Text>(false);
        for (int i = 0; i < tmpTexts.Length; i++)
            AddText(texts, tmpTexts[i].text);

        Text[] legacyTexts = root.GetComponentsInChildren<Text>(false);
        for (int i = 0; i < legacyTexts.Length; i++)
            AddText(texts, legacyTexts[i].text);

        return texts.ToArray();
    }

    public void RefreshLayoutHeight()
    {
        RectTransform rectTransform = GetComponent<RectTransform>();
        if (rectTransform == null)
            return;

        CaptureMinimumLayoutHeight();

        float height = minimumLayoutHeight;
        RectTransform bodyLayoutRoot = GetSearchTextRoot() as RectTransform;
        if (bodyLayoutRoot != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(bodyLayoutRoot);

            float bodyHeight = Mathf.Max(
                bodyLayoutRoot.rect.height,
                LayoutUtility.GetPreferredHeight(bodyLayoutRoot));
            float bodyTop = Mathf.Max(0f, -bodyLayoutRoot.anchoredPosition.y);
            height = Mathf.Max(height, bodyTop + bodyHeight);
        }

        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        LayoutElement layoutElement = GetComponent<LayoutElement>();
        if (layoutElement != null)
        {
            if (!Mathf.Approximately(layoutElement.minHeight, -1f))
                layoutElement.minHeight = -1f;

            if (Mathf.Abs(layoutElement.preferredHeight - height) > 0.5f)
                layoutElement.preferredHeight = height;
        }
    }

    private void CaptureMinimumLayoutHeight()
    {
        if (minimumLayoutHeight > 0f)
            return;

        RectTransform rectTransform = GetComponent<RectTransform>();
        if (rectTransform != null)
        {
            minimumLayoutHeight = Mathf.Max(
                0f,
                rectTransform.rect.height,
                rectTransform.sizeDelta.y);
        }
    }

    private Transform GetSearchTextRoot()
    {
        if (searchTextRoot != null)
            return searchTextRoot;

        searchTextRoot = FindChild(transform, "SearchTextRoot");
        if (searchTextRoot != null)
            return searchTextRoot;

        return FindChild(transform, "Body", "Text_Body", "Content", "Text_Content");
    }

    private void CacheReferences()
    {
        if (titleText == null)
            titleText = FindText(transform, "Title", "Text_Title");

        if (categoryText == null)
            categoryText = FindText(transform, "Category", "Text_Category");

        if (nicknameText == null)
            nicknameText = FindText(transform, "Nickname", "Text_Nickname");

        if (searchTextRoot == null)
            searchTextRoot = FindChild(transform, "SearchTextRoot");
    }

    private void EnableSelectableBodyTexts()
    {
        Transform root = GetSearchTextRoot();
        if (root == null)
            return;

        TMP_Text[] tmpTexts = root.GetComponentsInChildren<TMP_Text>(false);
        for (int i = 0; i < tmpTexts.Length; i++)
            SelectableTMPText.Ensure(tmpTexts[i]);
    }

    private string GetText(TMP_Text assignedText, params string[] fallbackNames)
    {
        TMP_Text text = assignedText != null ? assignedText : FindText(transform, fallbackNames);
        return text != null ? text.text : string.Empty;
    }

    private static void AddText(List<string> texts, string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
            texts.Add(text);
    }

    private static TMP_Text FindText(Transform root, params string[] names)
    {
        Transform child = FindChild(root, names);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    private static Transform FindChild(Transform root, params string[] names)
    {
        if (root == null)
            return null;

        for (int i = 0; i < names.Length; i++)
        {
            if (string.Equals(root.name, names[i], StringComparison.OrdinalIgnoreCase))
                return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), names);
            if (result != null)
                return result;
        }

        return null;
    }
}
