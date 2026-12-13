using System;
using System.Collections.Generic;

namespace Soenneker.Bradix;

internal static class BradixRovingFocusNavigator
{
    internal static T? FindTarget<T>(List<T> items, T current, string key, string? orientation, string? dir, bool loop,
        Predicate<T> focusable) where T : class
    {
        if (!focusable(current)) return null;
        for (int i = 0; i < items.Count; i++)
            if (ReferenceEquals(items[i], current))
                return FindTargetAt(items, i, key, orientation, dir, loop, focusable);

        return null;
    }

    internal static T? FindTargetAt<T>(List<T> items, int currentIndex, string key, string? orientation, string? dir,
        bool loop, Predicate<T> focusable) where T : class =>
        Traverse(items, items.Count, currentIndex, key, orientation, dir, loop, static (list, i) => list[i], focusable);

    internal static T? FindTargetAt<T>(BradixCollectionRegistry<T> items, int currentIndex, string key, string? orientation,
        string? dir, bool loop, Predicate<T> focusable) where T : class =>
        Traverse(items, items.Count, currentIndex, key, orientation, dir, loop, static (registry, i) => registry.At(i)!, focusable);

    private static T? Traverse<TCollection, T>(TCollection items, int count, int currentIndex, string key, string? orientation,
        string? dir, bool loop, Func<TCollection, int, T> at, Predicate<T> focusable) where T : class
    {
        if ((uint)currentIndex >= (uint)count || !TryGetTraversal(key, orientation, dir, currentIndex, count, out int index, out int step))
            return null;

        // Check only candidates in the direction of travel. A full wrap can return the current item.
        for (int remaining = count; remaining > 0; remaining--, index += step)
        {
            if ((uint)index >= (uint)count)
            {
                if (!loop) return null;
                index = step > 0 ? 0 : count - 1;
            }

            T candidate = at(items, index);
            if (focusable(candidate)) return candidate;
        }

        return null;
    }

    private static bool TryGetTraversal(string key, string? orientation, string? dir, int currentIndex, int count,
        out int index, out int step)
    {
        switch (key)
        {
            case "Home" or "PageUp":
                index = 0;
                step = 1;
                return true;
            case "End" or "PageDown":
                index = count - 1;
                step = -1;
                return true;
            case "ArrowLeft" or "ArrowRight" when orientation != "vertical":
                step = (key == "ArrowRight") != (dir == "rtl") ? 1 : -1;
                break;
            case "ArrowUp" or "ArrowDown" when orientation != "horizontal":
                step = key == "ArrowDown" ? 1 : -1;
                break;
            default:
                index = currentIndex;
                step = 0;
                return false;
        }

        index = currentIndex + step;
        return true;
    }

    public static bool IsNavigationKey(string key)
    {
        return key is "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" or "Home" or "End" or "PageUp" or "PageDown";
    }
}
