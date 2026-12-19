namespace Umbraco.Community.ContentChecks.Web.Suggestions;

/// <summary>
/// Sliding-window limit on suggestion requests: 10 a minute per user, in memory (per server).
/// </summary>
internal sealed class ContentCheckSuggestionRateLimiter
{
    /// <summary>The requests allowed per user in one window.</summary>
    internal const int MaxRequests = 10;

    /// <summary>The length of the sliding window.</summary>
    internal static TimeSpan Window => TimeSpan.FromMinutes(1);

    private readonly TimeProvider _timeProvider;
    private readonly Dictionary<string, Queue<DateTimeOffset>> _requests = new(StringComparer.Ordinal);
    private readonly object _lock = new();
    private DateTimeOffset _nextSweep;

    /// <summary>Initializes a new instance of the <see cref="ContentCheckSuggestionRateLimiter"/> class.</summary>
    /// <param name="timeProvider">The clock.</param>
    public ContentCheckSuggestionRateLimiter(TimeProvider timeProvider) => _timeProvider = timeProvider;

    /// <summary>
    /// Takes a slot for the user if one is free. When none is, <paramref name="retryAfterSeconds"/> is
    /// the whole seconds (at least 1) until the oldest slot frees; otherwise it is 0.
    /// </summary>
    /// <param name="userKey">The user to limit.</param>
    /// <param name="retryAfterSeconds">Seconds until the next free slot when refused.</param>
    /// <returns>True when a slot was taken.</returns>
    public bool TryAcquire(string userKey, out int retryAfterSeconds)
    {
        var now = _timeProvider.GetUtcNow();

        lock (_lock)
        {
            Sweep(now);

            if (!_requests.TryGetValue(userKey, out var slots))
            {
                slots = new Queue<DateTimeOffset>();
                _requests[userKey] = slots;
            }

            Prune(slots, now);

            if (slots.Count >= MaxRequests)
            {
                // Rounded up, so a wait of half a second says 1. Never more than the window, which a
                // clock that jumped back would otherwise exceed.
                var wait = slots.Peek() + Window - now;
                retryAfterSeconds = (int)Math.Ceiling((wait < Window ? wait : Window).TotalSeconds);
                return false;
            }

            slots.Enqueue(now);
            retryAfterSeconds = 0;
            return true;
        }
    }

    private static void Prune(Queue<DateTimeOffset> slots, DateTimeOffset now)
    {
        while (slots.Count > 0 && slots.Peek() + Window <= now)
        {
            slots.Dequeue();
        }
    }

    // Drops users with no slots left in the window, at most once per window, so memory stays bounded.
    private void Sweep(DateTimeOffset now)
    {
        if (now < _nextSweep)
        {
            return;
        }

        _nextSweep = now + Window;
        foreach (var (key, slots) in _requests.ToArray())
        {
            Prune(slots, now);
            if (slots.Count == 0)
            {
                _requests.Remove(key);
            }
        }
    }

    /// <summary>Gets the number of users currently held in memory.</summary>
    internal int TrackedUserCount
    {
        get
        {
            lock (_lock)
            {
                return _requests.Count;
            }
        }
    }
}
