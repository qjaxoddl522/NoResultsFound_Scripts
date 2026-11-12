public static class EndingEpilogueSelectionContext
{
    private static int endingNumber;

    public static void SetEnding(int value)
    {
        endingNumber = value;
    }

    public static bool TryGetEnding(out int value)
    {
        value = endingNumber;
        return value > 0;
    }

    public static void Clear()
    {
        endingNumber = 0;
    }
}
