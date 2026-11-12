using UnityEngine;

public interface IOSProgramMinimizeTargetProvider
{
    bool TryGetMinimizeTarget(OSProgramWindow window, out RectTransform target);
}
