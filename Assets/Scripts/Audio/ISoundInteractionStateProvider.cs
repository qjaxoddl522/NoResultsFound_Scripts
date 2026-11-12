public interface ISoundInteractionStateProvider
{
    bool TryGetSoundState(string stateKey, out string stateValue);
}
