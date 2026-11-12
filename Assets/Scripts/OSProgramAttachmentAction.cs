using UnityEngine;

public class OSProgramAttachmentAction : MonoBehaviour
{
    [SerializeField] private OSProgramIcon targetIcon;
    [SerializeField] private OSProgramDefinition targetProgram;
    [SerializeField] private string alertMessage = "새 프로그램이 설치되었습니다";
    [SerializeField] private bool activateIcon = true;
    [SerializeField] private bool suppressNotificationOnFirstInstall;
    [SerializeField] private bool invokeOnlyOnce = true;
    [SerializeField] private bool showAlert = true;
    [SerializeField] private bool showManualNotification;

    private bool hasInvoked;

    public void Invoke()
    {
        if (invokeOnlyOnce && hasInvoked)
            return;

        OSProgramIcon icon = FindTargetIcon();

        if (icon == null)
        {
            Debug.LogWarning("첨부파일 액션이 활성화할 프로그램 아이콘을 찾지 못함", this);
            return;
        }

        hasInvoked = true;

        bool wasInstalled = icon.gameObject.activeSelf;

        if (activateIcon)
            icon.gameObject.SetActive(true);

        OSProgramDefinition program = targetProgram != null ? targetProgram : icon.Program;
        if (program != null && program.UsesAttachmentReceivedFlag)
            program.MarkAttachmentReceived();

        if (suppressNotificationOnFirstInstall && !wasInstalled)
            return;

        if ((showAlert || showManualNotification)
            && (program == null || !program.UsesAttachmentReceivedFlag))
        {
            icon.ShowAlert(alertMessage);
        }
    }

    private OSProgramIcon FindTargetIcon()
    {
        if (targetIcon != null)
            return targetIcon;

        return FindProgramIcon(targetProgram);
    }

    public static OSProgramIcon FindProgramIcon(OSProgramDefinition program)
    {
        if (program == null)
            return null;

        OSProgramIcon[] icons = FindAllProgramIcons();

        for (int i = 0; i < icons.Length; i++)
        {
            OSProgramIcon icon = icons[i];

            if (icon != null && icon.Program == program)
                return icon;
        }

        return null;
    }

    private static OSProgramIcon[] FindAllProgramIcons()
    {
#if UNITY_2023_1_OR_NEWER
        return FindObjectsByType<OSProgramIcon>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        return FindObjectsOfType<OSProgramIcon>(true);
#endif
    }
}
