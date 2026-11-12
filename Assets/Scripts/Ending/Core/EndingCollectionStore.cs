using System.Collections.Generic;

public static class EndingCollectionStore
{
    public static bool IsCollected(int endingNumber)
    {
        return PlayerProgressMetaSaveService.IsEndingCollected(endingNumber);
    }

    public static bool MarkCollected(int endingNumber)
    {
        return PlayerProgressMetaSaveService.MarkEndingCollected(endingNumber);
    }

    public static List<int> GetCollectedNumbers(IEnumerable<int> endingNumbers)
    {
        List<int> collected = new List<int>();
        if (endingNumbers == null)
            return collected;

        foreach (int endingNumber in endingNumbers)
        {
            if (IsCollected(endingNumber))
                collected.Add(endingNumber);
        }

        return collected;
    }

    public static void ClearCollected(int endingNumber)
    {
        PlayerProgressMetaSaveService.ClearEndingCollected(endingNumber);
    }

    public static int ClearCollectedRange(int minEndingNumber, int maxEndingNumber)
    {
        return PlayerProgressMetaSaveService.ClearEndingCollectedRange(minEndingNumber, maxEndingNumber);
    }
}
