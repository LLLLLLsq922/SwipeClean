using System;

namespace SwipeClean.Cleaning
{
    /// <summary>Allocation-free FIFO queue with explicit overflow reporting.</summary>
    public sealed class BrushCommandQueue
    {
        private readonly (BrushCommand Command, double InputReceivedAt)[] _items;
        private int _head;
        private int _tail;

        public int Capacity => _items.Length;
        public int Count { get; private set; }

        public BrushCommandQueue(int capacity = 128)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            _items = new (BrushCommand, double)[capacity];
        }

        public bool TryEnqueue(in BrushCommand command, double inputReceivedAt = -1d)
        {
            if (Count == Capacity)
            {
                return false;
            }

            _items[_tail] = (command, inputReceivedAt);
            _tail = (_tail + 1) % Capacity;
            Count++;
            return true;
        }

        public bool TryDequeue(out BrushCommand command) => TryDequeue(out command, out _);

        public bool TryDequeue(out BrushCommand command, out double inputReceivedAt)
        {
            if (Count == 0)
            {
                command = default;
                inputReceivedAt = -1d;
                return false;
            }

            (command, inputReceivedAt) = _items[_head];
            _head = (_head + 1) % Capacity;
            Count--;
            return true;
        }

        public bool TryPeek(out BrushCommand command)
        {
            command = Count == 0 ? default : _items[_head].Command;
            return Count > 0;
        }

        public void Clear()
        {
            _head = 0;
            _tail = 0;
            Count = 0;
        }
    }
}

