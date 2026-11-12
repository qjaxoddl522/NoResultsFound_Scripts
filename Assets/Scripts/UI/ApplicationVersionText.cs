using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public sealed class ApplicationVersionText : MonoBehaviour
{
    [SerializeField] private string prefix = "Ver ";

    private void Awake()
    {
        TMP_Text versionText = GetComponent<TMP_Text>();
        versionText.text = $"{prefix}{Application.version}";
    }
}
