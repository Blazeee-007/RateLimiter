# RateLimiter

A thread-safe C# token bucket for controlling bursts and sustained request rates in a single process. Built for .NET 8 with no external packages or background timers.

## Quick start

From the repository root, reference the library in your application.

```sh
dotnet add path/to/App.csproj reference src/RateLimiter/RateLimiter.csproj
```

Create one bucket per shared budget and reuse it across requests. Creating a new bucket for every request resets the budget each time.

```csharp
using RateLimiter;

public sealed class RequestBudget
{
    private readonly TokenBucket _bucket = new(capacity: 10, tokensPerSecond: 2);

    public bool AllowRead() => _bucket.TryAcquire();
    public bool AllowExport() => _bucket.TryAcquire(cost: 5);
}
```

Share a single `RequestBudget` instance across callers. Ten reads or two exports can run immediately from a full bucket. Once depleted, the bucket earns enough for one read every 500 ms.

## How refill works

The bucket starts full. Each acquisition calculates elapsed time using a monotonic timestamp, adds earned credit up to capacity, then deducts the requested cost only if enough credit exists.

| Time | Request | Balance before charge | Result | Balance after |
| ---: | --- | ---: | --- | ---: |
| 0 ms | Export | 10 | Accepted | 5 |
| 0 ms | Export | 5 | Accepted | 0 |
| 250 ms | Read | 0.5 | Rejected | 0.5 |
| 500 ms | Read | 1 | Accepted | 0 |
| 8,000 ms | Export | 10 | Accepted | 5 |

A common refill bug discards fractional tokens whenever a caller polls too early. At two tokens per second, polling every 250 ms could then prevent the bucket from ever refilling. This implementation stores credit in timestamp units using `Int128`, so both failed and successful attempts preserve the remainder. Credit above capacity expires.

## API and limits

- `TokenBucket(int capacity, int tokensPerSecond, TimeProvider? clock = null)` accepts positive integer limits. The clock defaults to `TimeProvider.System`.
- `TryAcquire(int cost = 1)` returns `false` if the balance is insufficient or the cost exceeds capacity. It never queues requests or waits for a refill.
- Zero or negative capacity, rate, or cost throws `ArgumentOutOfRangeException`.
- A lock keeps refill and deduction atomic. Each call performs constant work and each bucket uses constant storage. Concurrent callers can contend for the lock.
- Each process maintains its own balance. Multiple replicas need shared coordination to enforce a global quota.

## Build and verify

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and run these commands from the repository root.

```sh
dotnet build -c Release
dotnet run --project tests/RateLimiter.Tests -c Release --no-build
```

The executable test suite prints one `PASS` line per check and exits with a nonzero status on failure. A manual clock makes timing tests repeatable without sleeps. Coverage includes burst exhaustion, weighted requests, fractional refill, idle capacity, concurrent access, and invalid inputs.

GitHub Actions runs the same commands on pushes and pull requests.

[Implementation](src/RateLimiter/TokenBucket.cs) | [Tests](tests/RateLimiter.Tests/Program.cs) | [CI workflow](.github/workflows/ci.yml)
