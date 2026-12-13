using System;
using System.Collections.Generic;

namespace Soenneker.Bradix;

internal static class BradixStringCollection
{
    internal static List<string> CopyValues(IEnumerable<string>? values, int extraCapacity = 0)
    {
        if (values is null)
            return [];

        if (values is ICollection<string> collection)
        {
            List<string> result = new(collection.Count + extraCapacity);
            result.AddRange(collection);
            return result;
        }

        if (values is IReadOnlyList<string> list)
        {
            List<string> result = new(list.Count + extraCapacity);
            for (var i = 0; i < list.Count; i++) result.Add(list[i]);
            return result;
        }

        if (values is IReadOnlyCollection<string> readOnlyCollection)
        {
            List<string> result = new(readOnlyCollection.Count + extraCapacity);
            foreach (string value in readOnlyCollection)
                result.Add(value);
            return result;
        }

        return [.. values];
    }

    internal static bool ContainsOrdinal(IEnumerable<string> values, string value)
    {
        if (values is HashSet<string> set && (set.Comparer == StringComparer.Ordinal || set.Comparer == EqualityComparer<string>.Default))
            return set.Contains(value);
        if (values is IReadOnlyList<string> list)
        {
            for (var i = 0; i < list.Count; i++)
                if (string.Equals(list[i], value, StringComparison.Ordinal)) return true;
            return false;
        }
        foreach (string candidate in values)
        {
            if (string.Equals(candidate, value, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    internal static List<string>? WithAdded(IReadOnlyCollection<string> values, string value)
    {
        if (ContainsOrdinal(values, value)) return null;
        var result = CopyValues(values, 1);
        result.Add(value);
        return result;
    }

    internal static List<string>? Without(IReadOnlyCollection<string> values, string value)
    {
        if (values.Count == 0) return null;
        if (values is IReadOnlyList<string> list)
        {
            int first = 0;
            while (first < list.Count && list[first] != value) first++;
            if (first == list.Count) return null;

            var result = new List<string>(list.Count - 1);
            for (int i = 0; i < first; i++) result.Add(list[i]);
            for (int i = first + 1; i < list.Count; i++)
            {
                string candidate = list[i];
                if (candidate != value) result.Add(candidate);
            }
            return result;
        }

        var filtered = new List<string>(values.Count);
        foreach (string candidate in values)
            if (candidate != value) filtered.Add(candidate);
        return filtered.Count == values.Count ? null : filtered;
    }
}
