using System;
using System.Collections.Generic;
using ProjectS.Shared.Characters;

namespace ProjectS.Server.Core
{
    /// <summary>
    /// Limits how many requests of one kind each character may send within a sliding window of ticks. Each kind of
    /// request owns its own limiter, which also tells a character's first refusal in a window from the ones that follow it,
    /// so a flood of requests cannot fill the log. All storage is allocated once, for the most characters the server holds.
    /// </summary>
    internal sealed class RequestRateLimiter
    {
        private readonly int _maximumRequests;
        private readonly uint _windowTicks;
        private readonly uint[] _acceptedTicks;
        private readonly int[] _acceptedCounts;
        private readonly int[] _nextIndices;
        private readonly uint[] _reportedTicks;
        private readonly bool[] _hasReported;
        private readonly Dictionary<CharacterId, int> _slots;
        private readonly Stack<int> _freeSlots;

        /// <param name="maximumRequests">Requests a character may send within one window. Positive.</param>
        /// <param name="windowTicks">Length of the window, in ticks. Positive.</param>
        /// <param name="capacity">Most characters tracked at once (Network.MaximumClients). Positive.</param>
        public RequestRateLimiter(int maximumRequests, uint windowTicks, int capacity)
        {
            if (maximumRequests <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumRequests), maximumRequests, "Must be positive.");
            }

            _maximumRequests = maximumRequests;
            _windowTicks = windowTicks;
            _acceptedTicks = new uint[capacity * maximumRequests];
            _acceptedCounts = new int[capacity];
            _nextIndices = new int[capacity];
            _reportedTicks = new uint[capacity];
            _hasReported = new bool[capacity];
            _slots = new Dictionary<CharacterId, int>(capacity);
            _freeSlots = new Stack<int>(capacity);

            for (int slot = capacity - 1; slot >= 0; slot--)
            {
                _freeSlots.Push(slot);
            }
        }

        /// <summary>Counts a request from a character, unless it would go over the limit.</summary>
        /// <returns>
        /// True when the character sent fewer than the maximum requests in the window that ends on
        /// <paramref name="tick"/>, the request then counting toward it; false when the request is over the rate.
        /// </returns>
        public bool TryAcquire(CharacterId character, uint tick)
        {
            if (!TryGetSlot(character, out int slot))
            {
                return false;
            }

            int first = slot * _maximumRequests;
            int next = _nextIndices[slot];
            bool isWindowFull = _acceptedCounts[slot] == _maximumRequests;

            // When the window is full, the next slot to overwrite holds the oldest accepted request.
            if (isWindowFull && tick - _acceptedTicks[first + next] < _windowTicks)
            {
                return false;
            }

            _acceptedTicks[first + next] = tick;
            _nextIndices[slot] = (next + 1) % _maximumRequests;
            _acceptedCounts[slot] = Math.Min(_acceptedCounts[slot] + 1, _maximumRequests);
            return true;
        }

        /// <summary>Forgets a character that left, freeing its storage for the next one.</summary>
        public void Remove(CharacterId character)
        {
            if (_slots.Remove(character, out int slot))
            {
                _acceptedCounts[slot] = 0;
                _nextIndices[slot] = 0;
                _hasReported[slot] = false;
                _freeSlots.Push(slot);
            }
        }

        /// <summary>Asks whether to report a request <see cref="TryAcquire"/> has just refused.</summary>
        /// <returns>True for the character's first refusal, and again once a window has passed since the last true.</returns>
        public bool TryReportRefusal(CharacterId character, uint tick)
        {
            if (
                !TryGetSlot(character, out int slot)
                || (_hasReported[slot] && tick - _reportedTicks[slot] < _windowTicks)
            )
            {
                return false;
            }

            _reportedTicks[slot] = tick;
            _hasReported[slot] = true;
            return true;
        }

        private bool TryGetSlot(CharacterId character, out int slot)
        {
            if (_slots.TryGetValue(character, out slot))
            {
                return true;
            }

            // More characters than the capacity never send requests at once, since the capacity is the client limit.
            if (!_freeSlots.TryPop(out slot))
            {
                return false;
            }

            _slots.Add(character, slot);
            return true;
        }
    }
}
