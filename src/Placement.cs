namespace MultiSelect;

public static class Placement
{
    /// <summary>
    /// Places items with the first strategy that works. Each strategy is retried while it makes progress,
    /// because an item may be blocked by another one of the group that has not moved yet.
    /// </summary>
    public static void Run<T>(IEnumerable<T> items, params Func<T, bool>[] strategies)
    {
        var pending = items.ToList();
        foreach (var tryPlace in strategies)
        {
            while (pending.RemoveAll(item => tryPlace(item)) > 0) { }
        }
    }
}
