using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ChatUnreadMessageIndicator : MonoBehaviour
{
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Button button;

    public event Action Clicked;

    private void Awake()
    {
        CacheReferences();
        Hide();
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

    public void Show(string text)
    {
        CacheReferences();

        if (messageText != null)
            messageText.text = text;

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);
    }

    public void Hide()
    {
        if (gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    private void CacheReferences()
    {
        if (messageText == null)
            messageText = GetComponentInChildren<TMP_Text>(true);

        if (button == null)
            button = GetComponent<Button>();

        if (button == null)
            button = GetComponentInChildren<Button>(true);

        if (button == null)
        {
            button = gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
        }

        if (button.targetGraphic == null)
            button.targetGraphic = GetComponent<Graphic>();
    }

    private void HandleClicked()
    {
        Clicked?.Invoke();
    }
}
