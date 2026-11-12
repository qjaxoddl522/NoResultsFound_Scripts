using System;
using UnityEngine;

[CreateAssetMenu(menuName = "OS/File System/Folder Lock")]
public class OSFolderLockSO : ScriptableObject
{
    [SerializeField] private string lockId = string.Empty;
    [SerializeField] private string password = string.Empty;
    [SerializeField] private string titleText = "Locked Folder";
    [TextArea]
    [SerializeField] private string messageText = "Enter the password.";
    [SerializeField] private string hintText = string.Empty;
    [SerializeField] private string errorText = "Incorrect password.";

    public string LockId => string.IsNullOrWhiteSpace(lockId) ? name : lockId.Trim();
    public string TitleText => titleText;
    public string MessageText => messageText;
    public string HintText => hintText;
    public string ErrorText => string.IsNullOrWhiteSpace(errorText) ? "Incorrect password." : errorText;

    public bool IsMatch(string enteredPassword)
    {
        return string.Equals(enteredPassword ?? string.Empty, password ?? string.Empty, StringComparison.Ordinal);
    }
}
