using System;

public static class EndingSignalBus
{
    public static event Action<string> SignalRaised;

    public static void Raise(string signalId)
    {
        if (string.IsNullOrWhiteSpace(signalId))
        {
            return;
        }

        SignalRaised?.Invoke(signalId.Trim());
    }
}
