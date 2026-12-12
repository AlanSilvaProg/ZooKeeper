using System.Collections.Generic;
using UnityEngine;

static class ClickableRegistry
{
    private static readonly List<IClickable> _clickables = new List<IClickable>();

    public static IReadOnlyList<IClickable> All => _clickables;

    public static void Register(IClickable clickable)
    {
        if (clickable == null || _clickables.Contains(clickable)) return;
        _clickables.Add(clickable);
    }

    public static void Unregister(IClickable clickable)
    {
        _clickables.Remove(clickable);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => _clickables.Clear();
}
