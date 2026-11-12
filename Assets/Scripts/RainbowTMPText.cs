using TMPro;
using UnityEngine;

public class RainbowTMPText : MonoBehaviour
{
    [SerializeField] private TMP_Text targetText;
    [SerializeField, Min(0f)] private float speed = 0.25f;
    [SerializeField, Range(0f, 1f)] private float saturation = 1f;
    [SerializeField, Range(0f, 1f)] private float brightness = 1f;
    [SerializeField] private bool useUnscaledTime;

    private void Awake()
    {
        CacheText();
    }

    private void Reset()
    {
        CacheText();
    }

    private void Update()
    {
        if (targetText == null)
            CacheText();

        if (targetText == null)
            return;

        float time = useUnscaledTime ? Time.unscaledTime : Time.time;
        float hue = Mathf.Repeat(time * speed, 1f);
        targetText.color = Color.HSVToRGB(hue, saturation, brightness);
    }

    private void CacheText()
    {
        if (targetText == null)
            targetText = GetComponent<TMP_Text>();
    }
}
