using RateLimiter;

(string Name, Action Run)[] tests =
[
    ("Initial burst and exhaustion", () =>
    {
        var bucket = new TokenBucket(3, 1, new ManualClock());
        Check(bucket.TryAcquire(3));
        Check(!bucket.TryAcquire());
    }),
    ("Rejected costs preserve balance", () =>
    {
        var bucket = new TokenBucket(3, 1, new ManualClock());
        Check(bucket.TryAcquire());
        Check(!bucket.TryAcquire(4));
        Check(!bucket.TryAcquire(3));
        Check(bucket.TryAcquire(2));
    }),
    ("Frequent polling retains fractional tokens", () =>
    {
        var clock = new ManualClock();
        var bucket = new TokenBucket(1, 3, clock);
        Check(bucket.TryAcquire());
        for (int i = 1; i <= 334; i++)
        {
            clock.Advance(1);
            Check(bucket.TryAcquire() == (i == 334));
        }
    }),
    ("Successful calls retain the remainder", () =>
    {
        var clock = new ManualClock();
        var bucket = new TokenBucket(2, 2, clock);
        Check(bucket.TryAcquire(2));
        clock.Advance(750);
        Check(bucket.TryAcquire());
        clock.Advance(250);
        Check(bucket.TryAcquire());
    }),
    ("Long idle time cannot bank excess tokens", () =>
    {
        var clock = new ManualClock();
        var bucket = new TokenBucket(2, int.MaxValue, clock);
        clock.Advance(long.MaxValue);
        Check(bucket.TryAcquire(2));
        Check(!bucket.TryAcquire());
    }),
    ("Concurrent callers share one budget", () =>
    {
        var bucket = new TokenBucket(100, 1, new ManualClock());
        int accepted = 0;
        Parallel.For(0, 10000, _ =>
        {
            if (bucket.TryAcquire()) Interlocked.Increment(ref accepted);
        });
        Check(accepted == 100);
    }),
    ("Invalid inputs throw", () =>
    {
        foreach (int value in new[] { -1, 0 })
        {
            ExpectInvalid(() => new TokenBucket(value, 1));
            ExpectInvalid(() => new TokenBucket(1, value));
            ExpectInvalid(() => new TokenBucket(1, 1).TryAcquire(value));
        }
    })
];

foreach (var test in tests)
{
    test.Run();
    Console.WriteLine($"PASS  {test.Name}");
}

static void Check(bool condition)
{
    if (!condition) throw new InvalidOperationException("Assertion failed");
}

static void ExpectInvalid(Action action)
{
    try { action(); }
    catch (ArgumentOutOfRangeException) { return; }
    throw new InvalidOperationException("Expected ArgumentOutOfRangeException");
}

sealed class ManualClock : TimeProvider
{
    private long _milliseconds;
    public override long TimestampFrequency => 1000;
    public override long GetTimestamp() => _milliseconds;
    public void Advance(long milliseconds) => _milliseconds += milliseconds;
}
