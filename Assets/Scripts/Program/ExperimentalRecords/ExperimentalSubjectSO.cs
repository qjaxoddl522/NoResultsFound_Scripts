using UnityEngine;

public enum ExperimentalSubjectGender
{
    Unknown,
    Male,
    Female
}

[CreateAssetMenu(menuName = "Program/Experimental Records/Subject", fileName = "ExperimentalSubject")]
public sealed class ExperimentalSubjectSO : ScriptableObject
{
    [SerializeField] private string subjectId = string.Empty;
    [SerializeField] private string displayName = string.Empty;
    [SerializeField] private int age;
    [SerializeField] private ExperimentalSubjectGender gender = ExperimentalSubjectGender.Unknown;

    public string SubjectId => Normalize(subjectId);
    public string DisplayName
    {
        get
        {
            string normalizedName = Normalize(displayName);
            return !string.IsNullOrEmpty(normalizedName) ? normalizedName : SubjectId;
        }
    }

    public int Age => Mathf.Max(0, age);
    public ExperimentalSubjectGender Gender => gender;

    public static string GetGenderLabel(ExperimentalSubjectGender value)
    {
        switch (value)
        {
            case ExperimentalSubjectGender.Male:
                return "\uB0A8\uC790";
            case ExperimentalSubjectGender.Female:
                return "\uC5EC\uC790";
            default:
                return "\uBBF8\uC0C1";
        }
    }

    private void OnValidate()
    {
        age = Mathf.Max(0, age);
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
