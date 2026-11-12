using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class WikiSearchHistoryItemView : MonoBehaviour
{
    [SerializeField] private Button button = null;
    [SerializeField] private Button removeButton = null;
    [SerializeField] private TMP_Text queryText = null;

    private UnityAction clickHandler;
    private UnityAction removeHandler;

    private void OnDestroy()
    {
        ClearHandlers();
    }

    public void Bind(
        WikiEntrySO entry,
        Action<WikiEntrySO> onSelected,
        Action<WikiEntrySO> onRemoved)
    {
        ClearHandlers();

        if (queryText != null)
            queryText.text = entry != null ? entry.EntryName : string.Empty;

        if (entry == null)
            return;

        if (button != null && onSelected != null)
        {
            clickHandler = () => onSelected(entry);
            button.onClick.AddListener(clickHandler);
        }

        if (removeButton != null && onRemoved != null)
        {
            removeHandler = () => onRemoved(entry);
            removeButton.onClick.AddListener(removeHandler);
        }
    }

    private void ClearHandlers()
    {
        if (button != null && clickHandler != null)
            button.onClick.RemoveListener(clickHandler);

        if (removeButton != null && removeHandler != null)
            removeButton.onClick.RemoveListener(removeHandler);

        clickHandler = null;
        removeHandler = null;
    }
}
