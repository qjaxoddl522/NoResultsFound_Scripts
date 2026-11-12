using System.Collections.Generic;
using UnityEngine;

// Stepped message and typing-prompt entrances; never changes saved progress.
public sealed class FakebookChatEntrance
{
    public const float Duration = .25f;
    public const int FramesPerSecond = 12;
    private const int Steps = 3;
    private const float Distance = 18;
    private sealed class Entrance
    {
        public string key;
        public RectTransform target;
        public CanvasGroup group;
        public Vector2 origin;
        public float direction, elapsed;
        public int step;
    }
    private readonly List<Entrance> active = new List<Entrance>(6);
    public int ActiveCount => active.Count;

    public void Bind(string key, RectTransform target, bool fromPlayer, bool animate)
    {
        Entrance entry = active.Find(item => item.key == key);
        if (entry == null && !animate) return;
        if (entry == null)
        {
            entry = new Entrance { key = key, direction = fromPlayer ? 1 : -1 };
            active.Add(entry);
        }
        // A rebound prompt keeps its elapsed time instead of restarting.
        if (entry.target != target) entry.origin = target.anchoredPosition;
        entry.target = target;
        entry.group = target.GetComponent<CanvasGroup>();
        if (entry.group == null) entry.group = target.gameObject.AddComponent<CanvasGroup>();
        Apply(entry);
    }

    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0) return;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            Entrance entry = active[i];
            if (entry.target == null) { active.RemoveAt(i); continue; }
            entry.elapsed += deltaTime;
            int step = Mathf.Min(Steps, Mathf.FloorToInt(entry.elapsed * FramesPerSecond + .0001f));
            if (step != entry.step)
            {
                entry.step = step;
                Apply(entry);
            }
            if (step == Steps) active.RemoveAt(i);
        }
    }

    public void Finish(RectTransform target)
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i].target != target) continue;
            active[i].step = Steps;
            Apply(active[i]);
            active.RemoveAt(i);
        }
    }

    public void MoveOrigin(RectTransform target, Vector2 position)
    {
        if (target == null) return;
        var entry = active.Find(item => item.target == target);
        if (entry == null) target.anchoredPosition = position;
        else
        {
            entry.origin = position;
            Apply(entry);
        }
    }

    public void FinishAll()
    {
        foreach (var entry in active)
        {
            entry.step = Steps;
            Apply(entry);
        }
        active.Clear();
    }

    private static void Apply(Entrance entry)
    {
        if (entry.target == null || entry.group == null) return;
        float t = entry.step / (float)Steps;
        float eased = 1 - Mathf.Pow(1 - t, 3);
        // Integer offsets give the slide the same deliberate, stepped feel as chat.
        entry.target.anchoredPosition = entry.origin + Vector2.right * (Mathf.Round(Distance * (1 - eased)) * entry.direction);
        entry.group.alpha = eased;
    }
}
