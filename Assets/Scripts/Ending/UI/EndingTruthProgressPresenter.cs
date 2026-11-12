using System;
using UnityEngine;

[Obsolete("Use EndingPanelController. This class only keeps old call sites compatible.")]
public sealed class EndingTruthProgressPresenter : MonoBehaviour
{
    public static void PlayThenLoadTitle(
        string titleSceneName,
        float fadeOutDuration = 1f,
        float fadeInDuration = 1f,
        Color? fadeColor = null)
    {
        EndingPanelController.PlayThenLoadTitle(titleSceneName, fadeOutDuration, fadeInDuration, fadeColor);
    }
}
