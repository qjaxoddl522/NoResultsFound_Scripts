using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 메시지 버블의 TMP 텍스트에 들어간 <link> 하이퍼링크 클릭을 감지해서 콜백으로 전달한다.
/// 채팅 첨부파일 설치 트리거에 사용된다.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class ChatAttachmentLink : MonoBehaviour, IPointerClickHandler
{
    private TMP_Text text;
    private Action<string> linkClicked;
    private bool linksEnabled = true;

    public void Setup(TMP_Text targetText, Action<string> onLinkClicked)
    {
        text = targetText != null ? targetText : GetComponent<TMP_Text>();
        linkClicked = onLinkClicked;
        linksEnabled = true;
    }

    public void SetEnabled(bool value)
    {
        linksEnabled = value;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!linksEnabled || linkClicked == null)
            return;

        if (text == null)
            text = GetComponent<TMP_Text>();

        if (text == null)
            return;

        Camera camera = ResolveEventCamera(eventData);
        int linkIndex = TMP_TextUtilities.FindIntersectingLink(text, eventData.position, camera);

        if (linkIndex < 0)
            return;

        TMP_LinkInfo linkInfo = text.textInfo.linkInfo[linkIndex];
        linkClicked(linkInfo.GetLinkID());
    }

    private Camera ResolveEventCamera(PointerEventData eventData)
    {
        Canvas canvas = GetComponentInParent<Canvas>();

        if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return eventData.pressEventCamera;
    }
}
