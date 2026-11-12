using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DarkWebMarketButtonFeedback : MonoBehaviour
{
    [SerializeField] private Button button = null;
    [SerializeField] private TMP_Text labelText = null;
    [SerializeField] private string clickedText = "대기열";
    [SerializeField] private bool disableAfterClick = true;
    [SerializeField] private Color clickedButtonColor = new Color(0.2f, 0.035f, 0.035f, 1f);
    [SerializeField] private Color clickedTextColor = new Color(0.62f, 0.62f, 0.62f, 1f);
    [SerializeField] private UnityEvent clicked = new UnityEvent();

    private Graphic targetGraphic;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        CacheReferences();

        if (button != null)
            button.onClick.AddListener(HandleClicked);
    }

    private void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(HandleClicked);
    }

    private void Reset()
    {
        CacheReferences();
    }

    private void CacheReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (labelText == null)
            labelText = GetComponentInChildren<TMP_Text>(true);

        if (button != null)
            targetGraphic = button.targetGraphic;
    }

    private void HandleClicked()
    {
        if (labelText != null)
        {
            labelText.text = clickedText;
            labelText.color = clickedTextColor;
        }

        if (targetGraphic != null)
            targetGraphic.color = clickedButtonColor;

        if (button != null && disableAfterClick)
            button.interactable = false;

        clicked?.Invoke();
    }
}
