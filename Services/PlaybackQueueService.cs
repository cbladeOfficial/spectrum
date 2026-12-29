using System;
using System.Collections.Generic;
using System.Linq;
using Spectrum.Models;

namespace Spectrum.Services;

public enum RepeatMode
{
    Off,
    All,
    One
}

public sealed class PlaybackQueueService
{
    private readonly List<MediaItem> _items = [];
    private readonly List<int> _order = [];
    private readonly Random _rng = new();

    private int _orderPosition = -1;

    public bool IsShuffleEnabled { get; private set; }
    public RepeatMode RepeatMode { get; private set; } = RepeatMode.Off;

    public IReadOnlyList<MediaItem> Items => _items;

    public MediaItem? CurrentItem =>
        _orderPosition >= 0 && _orderPosition < _order.Count
            ? _items[_order[_orderPosition]] : null;

    public event EventHandler<MediaItem?>? CurrentItemChanged;

    public void SetQueue(IEnumerable<MediaItem> items, int startIndex = 0)
    {
        _items.Clear();
        _items.AddRange(items);

        if (_items.Count == 0)
        {
            _order.Clear();
            _orderPosition = -1;
            CurrentItemChanged?.Invoke(this, null);
            return;
        }

        startIndex = Math.Clamp(startIndex, 0, _items.Count - 1);
        RebuildOrder(anchorItemIndex: startIndex);
        CurrentItemChanged?.Invoke(this, CurrentItem);
    }

    public void Enqueue(MediaItem item)
    {
        _items.Add(item);
        var newIndex = _items.Count - 1;
        _order.Add(newIndex);

        if (_orderPosition == -1)
        {
            _orderPosition = 0;
            CurrentItemChanged?.Invoke(this, CurrentItem);
        }
    }

    public void Clear()
    {
        _items.Clear();
        _order.Clear();
        _orderPosition = -1;
        CurrentItemChanged?.Invoke(this, null);
    }

    public MediaItem? Next(bool isAutoAdvance = false)
    {
        if (_order.Count == 0) return null;

        if (isAutoAdvance && RepeatMode == RepeatMode.One) return CurrentItem;

        if (_orderPosition + 1 < _order.Count)
        {
            _orderPosition++;
            CurrentItemChanged?.Invoke(this, CurrentItem);
            return CurrentItem;
        }

        if (RepeatMode == RepeatMode.All)
        {
            _orderPosition = 0;
            CurrentItemChanged?.Invoke(this, CurrentItem);
            return CurrentItem;
        }

        return null;
    }

    public MediaItem? Previous()
    {
        if (_order.Count == 0) return null;

        if (_orderPosition - 1 >= 0)
        {
            _orderPosition--;
            CurrentItemChanged?.Invoke(this, CurrentItem);
            return CurrentItem;
        }

        if (RepeatMode == RepeatMode.All)
        {
            _orderPosition = _order.Count - 1;
            CurrentItemChanged?.Invoke(this, CurrentItem);
            return CurrentItem;
        }

        return CurrentItem;
    }

    public void ToggleShuffle()
    {
        IsShuffleEnabled = !IsShuffleEnabled;

        if (_items.Count == 0) return;

        var currentIndex = _orderPosition >= 0 ? _order[_orderPosition] : 0;
        RebuildOrder(anchorItemIndex: currentIndex);
    }

    public RepeatMode CycleRepeatMode()
    {
        RepeatMode = RepeatMode switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off
        };
        return RepeatMode;
    }

    private void RebuildOrder(int anchorItemIndex)
    {
        _order.Clear();

        if (IsShuffleEnabled)
        {
            var remaining = Enumerable.Range(0, _items.Count)
                .Where(i => i != anchorItemIndex)
                .ToList();
            // shuffle....
            for (var i = remaining.Count - 1; i > 0; i--)
            {
                var j = _rng.Next(i + 1);
                (remaining[i], remaining[j]) = (remaining[j], remaining[i]);
            }

            _order.Add(anchorItemIndex);
            _order.AddRange(remaining);
            _orderPosition = 0;
        } else
        {
            for (var i = 0; i < _items.Count; i++)
            {
                _order.Add(i);
            }

            _orderPosition = anchorItemIndex;
        }
    }
}