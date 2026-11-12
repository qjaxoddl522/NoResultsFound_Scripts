using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MenubarItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("메뉴에 표시할 텍스트")]
    [SerializeField] private TMP_Text labelText;
    [Tooltip("마우스를 올렸을 때만 표시할 Hover 그래픽. 프리팹의 alpha 값을 호버 목표 alpha로 사용")]
    [SerializeField] private Graphic hoverGraphic;
    [Tooltip("클릭 이벤트를 받을 Button. 비워두면 루트 오브젝트에서 자동으로 찾거나 생성")]
    [SerializeField] private Button button;
    [Tooltip("Hover alpha가 변하는 시간")]
    [SerializeField] private float hoverFadeDuration = 0.08f;

    private UnityAction currentClickAction;
    private float hoverAlpha = 1f;
    private float targetHoverAlpha;
    private bool initialized;

    private void Awake()
    {
        Initialize();
        SetHoverAlphaImmediate(0f);
    }

    private void OnEnable()
    {
        Initialize();
        SetHoverAlphaImmediate(0f);
    }

    private void Update()
    {
        if (hoverGraphic == null)
            return;

        float currentAlpha = hoverGraphic.color.a;
        if (Mathf.Approximately(currentAlpha, targetHoverAlpha))
            return;

        float duration = Mathf.Max(0.001f, hoverFadeDuration);
        float nextAlpha = Mathf.MoveTowards(currentAlpha, targetHoverAlpha, Time.unscaledDeltaTime / duration);
        SetHoverAlpha(nextAlpha);
    }

    public void Configure(string label, UnityAction onClick)
    {
        SetText(label);
        SetClickAction(onClick);
    }

    public void SetText(string label)
    {
        Initialize();

        if (labelText != null)
            labelText.text = label;
    }

    public void SetClickAction(UnityAction onClick)
    {
        Initialize();

        if (button == null)
            return;

        if (currentClickAction != null)
            button.onClick.RemoveListener(currentClickAction);

        currentClickAction = onClick;

        if (currentClickAction != null)
            button.onClick.AddListener(currentClickAction);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        Initialize();
        targetHoverAlpha = hoverAlpha;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        targetHoverAlpha = 0f;
    }

    private void Initialize()
    {
        if (initialized)
            return;

        if (labelText == null)
            labelText = GetComponentInChildren<TMP_Text>(true);

        if (hoverGraphic == null)
            hoverGraphic = FindHoverGraphic();

        if (hoverGraphic != null)
        {
            hoverAlpha = hoverGraphic.color.a;
            hoverGraphic.raycastTarget = false;
        }

        if (labelText != null)
            labelText.raycastTarget = false;

        if (button == null)
            button = GetComponent<Button>();

        if (button == null)
        {
            button = gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
        }

        if (button.targetGraphic == null)
            button.targetGraphic = GetComponent<Graphic>();

        initialized = true;
    }

    private Graphic FindHoverGraphic()
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];

            if (child != null && child.name == "Hover" && child.TryGetComponent(out Graphic graphic))
                return graphic;
        }

        return null;
    }

    private void SetHoverAlphaImmediate(float alpha)
    {
        targetHoverAlpha = alpha;
        SetHoverAlpha(alpha);
    }

    private void SetHoverAlpha(float alpha)
    {
        if (hoverGraphic == null)
            return;

        Color color = hoverGraphic.color;
        color.a = alpha;
        hoverGraphic.color = color;
    }
}
