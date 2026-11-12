using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PostAuthorProfile
{
    public string authorId = string.Empty;
}

[CreateAssetMenu(menuName = "Program/Web/Post Author Profile Pool")]
public class PostAuthorProfilePool : ScriptableObject
{
    [SerializeField] private List<PostAuthorProfile> profiles = new List<PostAuthorProfile>();

    public IReadOnlyList<PostAuthorProfile> Profiles => profiles;
    public List<PostAuthorProfile> MutableProfiles => profiles;
}
