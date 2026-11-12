using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Program/Web/Login Config")]
public class WebLoginConfig : ScriptableObject
{
    [SerializeField] private List<WebLoginAccount> accounts = new List<WebLoginAccount>();

    public IReadOnlyList<WebLoginAccount> Accounts => accounts;

    public bool IsMatch(string enteredUsername, string enteredPassword)
    {
        return TryAuthenticate(enteredUsername, enteredPassword, out _);
    }

    public bool TryAuthenticate(string enteredUsername, string enteredPassword, out WebLoginAccount account)
    {
        if (accounts != null)
        {
            for (int i = 0; i < accounts.Count; i++)
            {
                WebLoginAccount candidate = accounts[i];
                if (candidate != null && candidate.IsMatch(enteredUsername, enteredPassword))
                {
                    account = candidate;
                    return true;
                }
            }
        }

        account = null;
        return false;
    }

    public WebLoginAccount FindAccount(string accountId)
    {
        string normalizedId = NormalizeAccountId(accountId);
        if (string.IsNullOrEmpty(normalizedId))
            return null;

        if (accounts != null)
        {
            for (int i = 0; i < accounts.Count; i++)
            {
                WebLoginAccount account = accounts[i];
                if (account != null && account.NormalizedId == normalizedId)
                    return account;
            }
        }

        return null;
    }

    public static string NormalizeAccountId(string accountId)
    {
        return string.IsNullOrWhiteSpace(accountId)
            ? string.Empty
            : accountId.Trim().ToLowerInvariant();
    }
}

[Serializable]
public sealed class WebLoginAccount
{
    [SerializeField] private string username;
    [SerializeField] private string password;

    public string Username => username;
    public string Password => password;
    public string NormalizedId => WebLoginConfig.NormalizeAccountId(username);

    public bool IsMatch(string enteredUsername, string enteredPassword)
    {
        return string.Equals(enteredUsername, username, StringComparison.Ordinal)
            && string.Equals(enteredPassword, password, StringComparison.Ordinal);
    }
}
