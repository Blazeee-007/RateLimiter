namespace RateLimiter;

/// <summary>A thread-safe token bucket that starts full and refills continuously.</summary>
public sealed class TokenBucket
{
    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private readonly int _tokensPerSecond;
    private readonly int _capacity;
    private readonly long _frequency;
    private long _last;
    private Int128 _balance;

    public TokenBucket(int capacity, int tokensPerSecond, TimeProvider? clock = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tokensPerSecond);
        _clock = clock ?? TimeProvider.System;
        _frequency = _clock.TimestampFrequency;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(_frequency);
        _capacity = capacity;
        _tokensPerSecond = tokensPerSecond;
        _balance = Units(capacity);
        _last = _clock.GetTimestamp();
    }

    // One token costs one second of timestamp ticks. This preserves partial
    // tokens across calls without rounding or overflowing a 64-bit product.
    private Int128 Units(int tokens) => (Int128)tokens * _frequency;

    /// <summary>Consumes the full cost immediately if available, or returns false.</summary>
    public bool TryAcquire(int cost = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cost);
        if (cost > _capacity) return false;

        lock (_gate)
        {
            long now = _clock.GetTimestamp();
            long elapsed = unchecked(now - _last);
            if (elapsed > 0)
            {
                _balance = Int128.Min(Units(_capacity), _balance + (Int128)elapsed * _tokensPerSecond);
                _last = now;
            }

            Int128 required = Units(cost);
            if (_balance < required) return false;

            _balance -= required;
            return true;
        }
    }
}
