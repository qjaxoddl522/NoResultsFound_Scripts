#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[Serializable]
public sealed class GoogleSheetsPostImportSource
{
    public bool enabled = true;
    public string localeCode = "ko";
    public string label = string.Empty;
    public string shareUrl = string.Empty;
}

[Serializable]
public sealed class GoogleSheetsPostImportProfile
{
    public string name = "Default";
    public WebSearchDatabase targetDatabase;
    public PostAuthorProfilePool profilePool;
    public DefaultAsset outputFolderAsset;

    [HideInInspector]
    public string outputFolder = "Assets/Data/Browser/CommunityPosts";
    public List<PostAuthorProfile> profiles = new List<PostAuthorProfile>();
    public List<GoogleSheetsPostImportSource> sources = new List<GoogleSheetsPostImportSource>();
}

public sealed class GoogleSheetsPostImportConfig : ScriptableObject
{
    public int activeProfileIndex;
    public List<GoogleSheetsPostImportProfile> importProfiles = new List<GoogleSheetsPostImportProfile>();

    [HideInInspector]
    public WebSearchDatabase targetDatabase;

    [HideInInspector]
    public PostAuthorProfilePool profilePool;

    [HideInInspector]
    public List<PostAuthorProfile> profiles = new List<PostAuthorProfile>();

    [HideInInspector]
    public List<GoogleSheetsPostImportSource> sources = new List<GoogleSheetsPostImportSource>();
}
#endif
