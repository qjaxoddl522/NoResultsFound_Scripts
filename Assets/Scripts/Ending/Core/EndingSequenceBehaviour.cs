using UnityEngine;

public abstract class EndingSequenceBehaviour : MonoBehaviour
{
    private bool isPlaying;
    private EndingDefinitionSO ending;
    private EndingController controller;

    public bool IsPlaying => isPlaying;
    public EndingDefinitionSO Ending => ending;
    public EndingController Controller => controller;

    public void Play(EndingDefinitionSO endingDefinition, EndingController endingController)
    {
        if (isPlaying)
        {
            return;
        }

        ending = endingDefinition;
        controller = endingController;
        isPlaying = true;
        OnPlay();
    }

    public void Stop()
    {
        if (!isPlaying)
        {
            return;
        }

        OnStop();
        isPlaying = false;
    }

    protected virtual void OnStop()
    {
    }

    protected abstract void OnPlay();
}
