using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class CommunityPostLinkOpener : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IPointerUpHandler
{
    [SerializeField] private TMP_Text linkText;
    [SerializeField] private Button blockedButton;

    private string pressedLink = string.Empty;
    private bool suppressedButtonClick;

    public void Setup(TMP_Text targetText, Button buttonToBlock)
    {
        linkText = targetText;
        blockedButton = buttonToBlock;

        if (linkText != null)
            linkText.raycastTarget = true;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressedLink = FindLink(eventData);
        suppressedButtonClick = !string.IsNullOrWhiteSpace(pressedLink);

        if (suppressedButtonClick && blockedButton != null)
            blockedButton.interactable = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        string link = !string.IsNullOrWhiteSpace(pressedLink)
            ? pressedLink
            : FindLink(eventData);

        if (string.IsNullOrWhiteSpace(link))
            return;

        string address = CommunityPostContentFormatter.TryGetCopyValueFromLinkId(link, out string copyValue)
            ? copyValue
            : link;
        OpenNewBrowserWindow(address);

        if (suppressedButtonClick)
            StartCoroutine(RestoreBlockedButtonNextFrame());
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (suppressedButtonClick)
            StartCoroutine(RestoreBlockedButtonNextFrame());
    }

    private string FindLink(PointerEventData eventData)
    {
        if (linkText == null || eventData == null)
            return string.Empty;

        int linkIndex = FindLinkIndex(eventData.position, ResolveEventCamera(eventData));
        if (linkIndex < 0)
            return string.Empty;

        TMP_LinkInfo linkInfo = linkText.textInfo.linkInfo[linkIndex];
        return linkInfo.GetLinkID();
    }

    public bool IsPointerOverLink(Vector2 screenPosition, Camera eventCamera)
    {
        return FindLinkIndex(screenPosition, eventCamera) >= 0;
    }

    private int FindLinkIndex(Vector2 screenPosition, Camera eventCamera)
    {
        if (linkText == null)
            return -1;

        linkText.ForceMeshUpdate();

        int linkIndex = TMP_TextUtilities.FindIntersectingLink(
            linkText,
            screenPosition,
            eventCamera);

        if (linkIndex < 0 || linkIndex >= linkText.textInfo.linkCount)
            return -1;

        return linkIndex;
    }

    private OSProgramWindow OpenNewBrowserWindow(string address)
    {
        OSProgramWindow sourceWindow = GetComponentInParent<OSProgramWindow>(true);
        OSProgramDefinition browserProgram = sourceWindow != null ? sourceWindow.ProgramDefinition : null;
        OSProgramManager programManager = FindFirstObjectByType<OSProgramManager>();

        if (programManager != null && browserProgram != null)
        {
            OSProgramWindow browserWindow = programManager.OpenProgram(browserProgram, true);
            ProgramBrowserController browser = browserWindow != null
                ? browserWindow.GetComponentInChildren<ProgramBrowserController>(true)
                : null;

            if (browser != null)
            {
                browser.NavigateTo(address);
                return browserWindow;
            }
        }

        Application.OpenURL(EnsureExternalUrl(address));
        return null;
    }

    private void RestoreBlockedButton()
    {
        if (!suppressedButtonClick)
            return;

        if (blockedButton != null)
            blockedButton.interactable = true;

        suppressedButtonClick = false;
        pressedLink = string.Empty;
    }

    private IEnumerator RestoreBlockedButtonNextFrame()
    {
        yield return null;
        RestoreBlockedButton();
    }

    private Camera ResolveEventCamera(PointerEventData eventData)
    {
        Canvas canvas = linkText != null ? linkText.canvas : GetComponentInParent<Canvas>();
        if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return eventData.pressEventCamera != null ? eventData.pressEventCamera : eventData.enterEventCamera;
    }

    private static string EnsureExternalUrl(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return string.Empty;

        string trimmed = address.Trim();
        if (trimmed.Contains("://"))
            return trimmed;

        return $"https://{trimmed}";
    }
}
