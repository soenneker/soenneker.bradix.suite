using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Soenneker.Bradix;

/// <summary>
/// Ordered key/value storage modeled after the Radix collection substrate.
/// Updating an existing key preserves its position unless explicitly reinserted.
/// </summary>
public sealed class BradixOrderedDictionary<TKey, TValue> : IEnumerable<KeyValuePair<TKey, TValue>>
    where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _map;
    private readonly List<TKey> _keys;
    private Dictionary<TKey, int>? _positions;
    private int _scannedPositions;

    public BradixOrderedDictionary()
    {
        _map = new Dictionary<TKey, TValue>();
        _keys = [];
    }

    public BradixOrderedDictionary(IEnumerable<KeyValuePair<TKey, TValue>> entries)
    {
        var capacity = entries is ICollection<KeyValuePair<TKey, TValue>> collection ? collection.Count : 0;

        _map = capacity > 0 ? new Dictionary<TKey, TValue>(capacity) : new Dictionary<TKey, TValue>();
        _keys = capacity > 0 ? new List<TKey>(capacity) : [];

        foreach (KeyValuePair<TKey, TValue> entry in entries)
        {
            Set(entry.Key, entry.Value);
        }
    }

    private BradixOrderedDictionary(int capacity)
    {
        _map = capacity > 0 ? new Dictionary<TKey, TValue>(capacity) : new Dictionary<TKey, TValue>();
        _keys = capacity > 0 ? new List<TKey>(capacity) : [];
    }

    /// <summary>
    /// Gets or sets count.
    /// </summary>
    public int Count => _keys.Count;

    /// <summary>
    /// Gets or sets keys.
    /// </summary>
    public IEnumerable<TKey> Keys => _keys;

    /// <summary>
    /// Gets values.
    /// </summary>
    public IEnumerable<TValue> Values
    {
        get
        {
            foreach (TKey key in _keys)
            {
                yield return _map[key];
            }
        }
    }

    /// <summary>
    /// Gets or sets the element at the specified index.
    /// </summary>
    /// <param name="key">The key.</param>
    public TValue this[TKey key]
    {
        get => _map[key];
        set => Set(key, value);
    }

    /// <summary>
    /// Returns the value produced by contains Key.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <returns>true if retrieves contains key from the Bradix Ordered Dictionary; otherwise, false.</returns>
    public bool ContainsKey(TKey key)
    {
        return _map.ContainsKey(key);
    }

    /// <summary>
    /// Attempts to get value.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <param name="value">CSS value used to construct the utility class.</param>
    /// <returns>true if a matching value was found and assigned to the output parameter; otherwise, false.</returns>
    public bool TryGetValue(TKey key, out TValue value)
    {
        return _map.TryGetValue(key, out value!);
    }

    /// <summary>
    /// Sets the value.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <param name="value">CSS value used to construct the utility class.</param>
    /// <returns>The resulting bradix Ordered Dictionary.</returns>
    public BradixOrderedDictionary<TKey, TValue> Set(TKey key, TValue value)
    {
        SetItem(key, value);
        return this;
    }

    internal bool SetItem(TKey key, TValue value)
    {
        ref TValue? slot = ref CollectionsMarshal.GetValueRefOrAddDefault(_map, key, out bool exists);
        if (exists && !typeof(TValue).IsValueType && ReferenceEquals(slot, value))
            return false;

        slot = value;
        if (!exists)
        {
            _positions?.Add(key, _keys.Count);
            _keys.Add(key);
        }

        return true;
    }

    /// <summary>
    /// Inserts bradix Ordered Dictionary for the Bradix Ordered Dictionary.
    /// </summary>
    /// <param name="index">Zero-based position of the target item.</param>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <param name="value">CSS value used to construct the utility class.</param>
    /// <returns>The resulting bradix Ordered Dictionary.</returns>
    public BradixOrderedDictionary<TKey, TValue> Insert(int index, TKey key, TValue value)
    {
        int position = NormalizeLookupIndex(index, Count);
        if (position < 0 || (position == Count - 1 && _map.ContainsKey(key)))
            return Set(key, value);

        return InsertAtBoundary(index < 0 ? position + 1 : position, key, value);
    }

    private BradixOrderedDictionary<TKey, TValue> InsertAtBoundary(int position, TKey key, TValue value)
    {
        ref TValue? slot = ref CollectionsMarshal.GetValueRefOrAddDefault(_map, key, out bool exists);
        slot = value;
        if (exists)
        {
            int previous = _positions is null ? _keys.IndexOf(key) : _positions[key];
            if (previous < position) position--;
            if (previous == position) return this;

            // Shift only the intervening keys, even for moves near the front of a long list.
            Span<TKey> keys = CollectionsMarshal.AsSpan(_keys);
            if (previous < position)
                keys[(previous + 1)..(position + 1)].CopyTo(keys[previous..]);
            else
                keys[position..previous].CopyTo(keys[(position + 1)..]);
            _keys[position] = key;
            UpdatePositions(Math.Min(position, previous), Math.Max(position, previous));
        }
        else
        {
            _keys.Insert(position, key);
            UpdatePositions(position, _keys.Count - 1);
        }
        return this;
    }

    /// <summary>
    /// Removes the entry associated with the specified key.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <returns>true if an entry was removed; otherwise, false.</returns>
    public bool Delete(TKey key)
    {
        bool removed = _map.Remove(key);

        if (removed)
        {
            if (_positions is null)
            {
                _keys.Remove(key);
                _scannedPositions = 0;
            }
            else
            {
                _positions.Remove(key, out int position);
                _keys.RemoveAt(position);
                UpdatePositions(position, _keys.Count - 1);
            }
        }

        return removed;
    }

    /// <summary>
    /// Deletes at.
    /// </summary>
    /// <param name="index">Zero-based position of the target item.</param>
    /// <returns>true if an entry was removed; otherwise, false.</returns>
    public bool DeleteAt(int index)
    {
        int safeIndex = NormalizeLookupIndex(index, _keys.Count);
        if (safeIndex < 0)
            return false;

        if (!_map.Remove(_keys[safeIndex]))
            return false;

        _positions?.Remove(_keys[safeIndex]);
        _keys.RemoveAt(safeIndex);
        UpdatePositions(safeIndex, _keys.Count - 1);
        return true;
    }

    /// <summary>
    /// Removes all entries managed by the Bradix Ordered Dictionary.
    /// </summary>
    public void Clear()
    {
        _map.Clear();
        _keys.Clear();
        InvalidatePositions();
    }

    /// <summary>
    /// Finds of.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <returns>The resulting value.</returns>
    public int IndexOf(TKey key)
    {
        if (key is null) return -1;
        if (_keys.Count < 32) return _keys.IndexOf(key);
        if (_positions is null)
        {
            // Build the index only after scans have covered roughly one full collection.
            if (_scannedPositions < _keys.Count)
            {
                int position = _keys.IndexOf(key);
                int cost = position < 0 ? _keys.Count : position + 1;
                _scannedPositions += Math.Min(cost, _keys.Count - _scannedPositions);
                return position;
            }
            var positions = new Dictionary<TKey, int>(_keys.Count);
            for (int i = 0; i < _keys.Count; i++) positions.Add(_keys[i], i);
            _positions = positions;
        }
        return _positions.TryGetValue(key, out int index) ? index : -1;
    }

    private void UpdatePositions(int first, int last)
    {
        // Keep local edits cheap. Defer a larger rebuild until lookups justify it again.
        if (_positions is null || last - first >= 32 || _keys.Count < 32)
        {
            InvalidatePositions();
            return;
        }

        for (int i = first; i <= last; i++)
            _positions[_keys[i]] = i;
    }

    private void InvalidatePositions()
    {
        _positions = null;
        _scannedPositions = 0;
    }

    /// <summary>
    /// Returns the value produced by key At.
    /// </summary>
    /// <param name="index">Zero-based position of the target item.</param>
    /// <returns>The resulting key.</returns>
    public TKey? KeyAt(int index)
    {
        return TryGetKeyAt(index, out TKey key) ? key : default;
    }

    /// <summary>
    /// Returns the value produced by at.
    /// </summary>
    /// <param name="index">Zero-based position of the target item.</param>
    /// <returns>The resulting value.</returns>
    public TValue? At(int index)
    {
        return TryGetKeyAt(index, out TKey key) ? _map[key] : default;
    }

    /// <summary>
    /// Returns the value produced by entry At.
    /// </summary>
    /// <param name="index">Zero-based position of the target item.</param>
    /// <returns>The resulting key Value Pair.</returns>
    public KeyValuePair<TKey, TValue>? EntryAt(int index)
    {
        return TryGetKeyAt(index, out TKey key) ? new KeyValuePair<TKey, TValue>(key, _map[key]) : null;
    }

    /// <summary>
    /// Returns the value produced by before.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <returns>The resulting key Value Pair.</returns>
    public KeyValuePair<TKey, TValue>? Before(TKey key)
    {
        int index = IndexOf(key);
        return index <= 0 ? null : EntryAt(index - 1);
    }

    /// <summary>
    /// Returns the value produced by after.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <returns>The resulting key Value Pair.</returns>
    public KeyValuePair<TKey, TValue>? After(TKey key)
    {
        int index = IndexOf(key);
        return index < 0 || index >= Count - 1 ? null : EntryAt(index + 1);
    }

    /// <summary>
    /// Returns the value produced by first.
    /// </summary>
    /// <returns>The resulting key Value Pair.</returns>
    public KeyValuePair<TKey, TValue>? First()
    {
        return EntryAt(0);
    }

    /// <summary>
    /// Returns the value produced by last.
    /// </summary>
    /// <returns>The resulting key Value Pair.</returns>
    public KeyValuePair<TKey, TValue>? Last()
    {
        return EntryAt(-1);
    }

    /// <summary>
    /// Sets before.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <param name="newKey">Replacement key to insert.</param>
    /// <param name="value">CSS value used to construct the utility class.</param>
    /// <returns>The resulting bradix Ordered Dictionary.</returns>
    public BradixOrderedDictionary<TKey, TValue> SetBefore(TKey key, TKey newKey, TValue value)
    {
        int index = IndexOf(key);
        return index < 0 ? this : InsertAtBoundary(index, newKey, value);
    }

    /// <summary>
    /// Sets after.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <param name="newKey">Replacement key to insert.</param>
    /// <param name="value">CSS value used to construct the utility class.</param>
    /// <returns>The resulting bradix Ordered Dictionary.</returns>
    public BradixOrderedDictionary<TKey, TValue> SetAfter(TKey key, TKey newKey, TValue value)
    {
        int index = IndexOf(key);
        return index < 0 ? this : InsertAtBoundary(index + 1, newKey, value);
    }

    /// <summary>
    /// Creates from bradix Ordered Dictionary.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <param name="offset">Zero-based offset from the start of the input.</param>
    /// <returns>The resulting value.</returns>
    public TValue? From(TKey key, int offset)
    {
        int index = IndexOf(key);
        if (index < 0)
        {
            return default;
        }

        int destination = (int)Math.Clamp((long)index + offset, 0, Count - 1);
        return At(destination);
    }

    /// <summary>
    /// Returns the value produced by key From.
    /// </summary>
    /// <param name="key">Key used to locate the target entry.</param>
    /// <param name="offset">Zero-based offset from the start of the input.</param>
    /// <returns>The resulting key.</returns>
    public TKey? KeyFrom(TKey key, int offset)
    {
        int index = IndexOf(key);
        if (index < 0)
        {
            return default;
        }

        int destination = (int)Math.Clamp((long)index + offset, 0, Count - 1);
        return KeyAt(destination);
    }

    /// <summary>
    /// Finds bradix Ordered Dictionary.
    /// </summary>
    /// <param name="predicate">Condition used to select matching values.</param>
    /// <returns>The resulting key Value Pair.</returns>
    public KeyValuePair<TKey, TValue>? Find(Predicate<KeyValuePair<TKey, TValue>> predicate)
    {
        foreach (KeyValuePair<TKey, TValue> entry in this)
        {
            if (predicate(entry))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds index.
    /// </summary>
    /// <param name="predicate">Condition used to select matching values.</param>
    /// <returns>The resulting value.</returns>
    public int FindIndex(Predicate<KeyValuePair<TKey, TValue>> predicate)
    {
        var index = 0;

        foreach (KeyValuePair<TKey, TValue> entry in this)
        {
            if (predicate(entry))
            {
                return index;
            }

            index++;
        }

        return -1;
    }

    /// <summary>
    /// Filters bradix Ordered Dictionary.
    /// </summary>
    /// <param name="predicate">Condition used to select matching values.</param>
    /// <returns>The resulting bradix Ordered Dictionary.</returns>
    public BradixOrderedDictionary<TKey, TValue> Filter(Predicate<KeyValuePair<TKey, TValue>> predicate)
    {
        var filtered = new BradixOrderedDictionary<TKey, TValue>(_keys.Count);

        foreach (KeyValuePair<TKey, TValue> entry in this)
        {
            if (predicate(entry))
                filtered.Set(entry.Key, entry.Value);
        }

        return filtered;
    }

    /// <summary>
    /// Converts to sorted.
    /// </summary>
    /// <param name="comparison">Comparison for the to sorted operation.</param>
    /// <returns>The resulting bradix Ordered Dictionary.</returns>
    public BradixOrderedDictionary<TKey, TValue> ToSorted(Comparison<KeyValuePair<TKey, TValue>> comparison)
    {
        var entries = new KeyValuePair<TKey, TValue>[_keys.Count];
        int index = 0;
        foreach (var entry in this)
            entries[index++] = entry;

        Array.Sort(entries, comparison);
        var sorted = new BradixOrderedDictionary<TKey, TValue>(entries.Length);
        foreach (var entry in entries)
            sorted.Set(entry.Key, entry.Value);
        return sorted;
    }

    /// <summary>
    /// Converts to reversed.
    /// </summary>
    /// <returns>The resulting bradix Ordered Dictionary.</returns>
    public BradixOrderedDictionary<TKey, TValue> ToReversed()
    {
        var reversed = new BradixOrderedDictionary<TKey, TValue>(_keys.Count);

        for (int i = _keys.Count - 1; i >= 0; i--)
        {
            TKey key = _keys[i];
            reversed.Set(key, _map[key]);
        }

        return reversed;
    }

    /// <summary>
    /// Gets enumerator.
    /// </summary>
    /// <returns>The requested enumerator.</returns>
    public Enumerator GetEnumerator() => new(this);

    IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    /// <summary>
    /// Represents the enumerator structure.
    /// </summary>
    public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>
    {
        private readonly BradixOrderedDictionary<TKey, TValue>? _dictionary;
        private int _index;

        internal Enumerator(BradixOrderedDictionary<TKey, TValue> dictionary)
        {
            _dictionary = dictionary;
            _index = -1;
            Current = default;
        }

        /// <summary>
        /// Gets current.
        /// </summary>
        public KeyValuePair<TKey, TValue> Current { get; private set; }

        readonly object IEnumerator.Current => Current;

        /// <summary>
        /// Advances the enumerator to the next key/value pair.
        /// </summary>
        /// <returns>true if the enumerator advanced to another item; false if it reached the end.</returns>
        public bool MoveNext()
        {
            if (_dictionary is null) return false;
            int nextIndex = _index + 1;

            if (nextIndex >= _dictionary._keys.Count)
            {
                _index = _dictionary._keys.Count;
                Current = default;
                return false;
            }

            _index = nextIndex;
            TKey key = _dictionary._keys[nextIndex];
            Current = new KeyValuePair<TKey, TValue>(key, _dictionary._map[key]);
            return true;
        }

        /// <summary>
        /// Resets enumerator.
        /// </summary>
        public void Reset()
        {
            _index = -1;
            Current = default;
        }

        /// <summary>
        /// Releases resources used by the current instance.
        /// </summary>
        public readonly void Dispose()
        {
        }
    }

    private static int NormalizeLookupIndex(int index, int count)
    {
        if (count == 0)
        {
            return -1;
        }

        int normalized = index >= 0 ? index : count + index;
        return normalized < 0 || normalized >= count ? -1 : normalized;
    }

    private bool TryGetKeyAt(int index, out TKey key)
    {
        int safeIndex = NormalizeLookupIndex(index, _keys.Count);
        if (safeIndex < 0)
        {
            key = default!;
            return false;
        }

        key = _keys[safeIndex];
        return true;
    }
}
