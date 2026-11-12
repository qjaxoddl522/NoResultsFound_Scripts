using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BookmarkItem : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Button selectButton;
    [SerializeField] private Button removeButton;

    private Action selected;
    private Action removed;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnDestroy()
    {
        if (removeButton != null)
            removeButton.onClick.RemoveListener(Remove);

        if (selectButton != null)
            selectButton.onClick.RemoveListener(Select);
    }

    public void Configure(string title, Action selected, Action removed)
    {
        CacheReferences();

        this.selected = selected;
        this.removed = removed;

        if (titleText != null)
            titleText.text = title ?? string.Empty;

        if (removeButton != null)
        {
            removeButton.onClick.RemoveListener(Remove);
            removeButton.onClick.AddListener(Remove);
        }

        if (selectButton != null)
        {
            selectButton.onClick.RemoveListener(Select);
            selectButton.onClick.AddListener(Select);
        }
    }

    public void Select()
    {
        selected?.Invoke();
    }

    private void Remove()
    {
        removed?.Invoke();
    }

    private void CacheReferences()
    {
        if (titleText == null)
            titleText = GetComponentInChildren<TMP_Text>(true);

        if (selectButton == null)
        {
            selectButton = GetComponent<Button>();
            if (selectButton == null)
            {
                selectButton = gameObject.AddComponent<Button>();
                selectButton.targetGraphic = GetComponent<Graphic>();
                selectButton.transition = Selectable.Transition.None;
            }
        }

        if (removeButton == null)
        {
            Transform buttonTransform = FindChild(transform, "BookmarkButton");
            removeButton = buttonTransform != null ? buttonTransform.GetComponent<Button>() : GetComponentInChildren<Button>(true);

            if (removeButton == null && buttonTransform != null)
            {
                removeButton = buttonTransform.gameObject.AddComponent<Button>();
                removeButton.targetGraphic = buttonTransform.GetComponent<Graphic>();
                removeButton.transition = Selectable.Transition.None;
            }
        }

        // selectButton과 동일한 버튼이 removeButton으로 잡히면
        // 클릭 시 Select와 Remove가 동시에 실행되므로 분리한다.
        if (removeButton == selectButton)
            removeButton = null;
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
