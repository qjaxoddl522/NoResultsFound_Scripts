using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "IntroBootSequence",
    menuName = "Darkweb/Intro/Boot Sequence")]
public sealed class IntroBootSequenceSO : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [SerializeField] private string message;
        [SerializeField] private string status;
        [Tooltip(
            "Base delay after this line. Global Log Playback Speed affects it.")]
        [SerializeField, Min(0f)] private float delayAfter = 0.25f;
        [Tooltip(
            "Use an exact delay for this line, ignoring Global Log Playback Speed.")]
        [SerializeField] private bool useFixedDelay;
        [SerializeField, Min(0f)] private float fixedDelayAfter = 0.25f;

        public Entry(string message, string status, float delayAfter)
            : this(
                message,
                status,
                delayAfter,
                false,
                delayAfter)
        {
        }

        public Entry(
            string message,
            string status,
            float delayAfter,
            bool useFixedDelay,
            float fixedDelayAfter)
        {
            this.message = message ?? string.Empty;
            this.status = status ?? string.Empty;
            this.delayAfter = Mathf.Max(0f, delayAfter);
            this.useFixedDelay = useFixedDelay;
            this.fixedDelayAfter = Mathf.Max(0f, fixedDelayAfter);
        }

        public string Message => message ?? string.Empty;
        public string Status => status ?? string.Empty;
        public float DelayAfter => Mathf.Max(0f, delayAfter);
        public bool UseFixedDelay => useFixedDelay;
        public float FixedDelayAfter =>
            Mathf.Max(0f, fixedDelayAfter);

        public float ResolveDelay(float globalPlaybackSpeed)
        {
            if (useFixedDelay)
                return FixedDelayAfter;

            float safeSpeed =
                globalPlaybackSpeed > 0f ? globalPlaybackSpeed : 1f;
            return DelayAfter / safeSpeed;
        }
    }

    [Header("Playback")]
    [Tooltip(
        "Global boot-log speed. 2 is twice as fast; 0.5 is half speed.")]
    [SerializeField, Range(0.1f, 5f)]
    private float logPlaybackSpeed = 1f;

    [SerializeField] private List<Entry> entries = new List<Entry>();

    public IReadOnlyList<Entry> Entries => entries;
    public float LogPlaybackSpeed =>
        logPlaybackSpeed > 0f ? logPlaybackSpeed : 1f;

    public float GetDelayAfter(Entry entry)
    {
        return entry != null
            ? entry.ResolveDelay(LogPlaybackSpeed)
            : 0f;
    }

    public float RevealDuration
    {
        get
        {
            if (entries == null || entries.Count <= 1)
                return 0f;

            float duration = 0f;
            for (int i = 0; i < entries.Count - 1; i++)
            {
                Entry entry = entries[i];
                if (entry != null)
                    duration += GetDelayAfter(entry);
            }

            return duration;
        }
    }

    public void ReplaceEntries(IEnumerable<Entry> replacement)
    {
        entries = replacement != null
            ? new List<Entry>(replacement)
            : new List<Entry>();
    }

    private void OnValidate()
    {
        if (logPlaybackSpeed <= 0f)
            logPlaybackSpeed = 1f;
        else
            logPlaybackSpeed = Mathf.Clamp(logPlaybackSpeed, 0.1f, 5f);

        if (entries == null)
            entries = new List<Entry>();
    }
}
