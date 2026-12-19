using NUnit.Framework;
using Umbraco.Community.ContentChecks.Web.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

[TestFixture]
public class RateLimitingSuggestionsTests
{
    private ManualTimeProvider _clock = null!;
    private ContentCheckSuggestionRateLimiter _limiter = null!;

    [SetUp]
    public void SetUp()
    {
        _clock = new ManualTimeProvider();
        _limiter = new ContentCheckSuggestionRateLimiter(_clock);
    }

    [Test]
    public void TenRequestsInAMinuteAreAllowed()
    {
        var allowed = Enumerable.Range(0, 10).Count(_ => _limiter.TryAcquire("a", out _));

        Assert.That(allowed, Is.EqualTo(10));
    }

    [Test]
    public void TheEleventhRequestInAMinuteIsRefused()
    {
        Burst("a", 10);

        Assert.That(_limiter.TryAcquire("a", out _), Is.False);
    }

    [Test]
    public void ARefusedRequestSaysHowManySecondsUntilTheOldestSlotFrees()
    {
        Burst("a", 1);
        _clock.Advance(TimeSpan.FromSeconds(20));
        Burst("a", 9);

        _limiter.TryAcquire("a", out var retryAfter);

        Assert.That(retryAfter, Is.EqualTo(40));
    }

    [Test]
    public void ARetryTimeWithAFractionOfASecondIsRoundedUp()
    {
        Burst("a", 10);
        _clock.Advance(TimeSpan.FromMilliseconds(20_500));

        _limiter.TryAcquire("a", out var retryAfter);

        Assert.That(retryAfter, Is.EqualTo(40));
    }

    [Test]
    public void ARetryTimeUnderASecondIsAtLeastOneSecond()
    {
        Burst("a", 10);
        _clock.Advance(TimeSpan.FromMilliseconds(59_500));

        _limiter.TryAcquire("a", out var retryAfter);

        Assert.That(retryAfter, Is.EqualTo(1));
    }

    [Test]
    public void ARetryTimeIsNeverLongerThanTheWindowWhenTheClockJumpsBack()
    {
        Burst("a", 10);
        _clock.Advance(TimeSpan.FromMinutes(-10));

        _limiter.TryAcquire("a", out var retryAfter);

        Assert.That(retryAfter, Is.EqualTo(60));
    }

    [Test]
    public void AnAllowedRequestHasNoRetryTime()
    {
        _limiter.TryAcquire("a", out var retryAfter);

        Assert.That(retryAfter, Is.EqualTo(0));
    }

    [Test]
    public void ARefusedRequestDoesNotUseUpASlot()
    {
        Burst("a", 11);
        _clock.Advance(TimeSpan.FromSeconds(60));

        Assert.That(_limiter.TryAcquire("a", out _), Is.True);
    }

    [Test]
    public void EachUserHasTheirOwnAllowance()
    {
        Burst("a", 10);

        Assert.That(_limiter.TryAcquire("b", out _), Is.True);
    }

    [Test]
    public void ASlotFreesAMinuteAfterItWasTaken()
    {
        Burst("a", 10);
        _clock.Advance(TimeSpan.FromSeconds(60));

        Assert.That(_limiter.TryAcquire("a", out _), Is.True);
    }

    [Test]
    public void ASlotIsNotFreeJustBeforeAMinutePasses()
    {
        Burst("a", 10);
        _clock.Advance(TimeSpan.FromSeconds(59));

        Assert.That(_limiter.TryAcquire("a", out _), Is.False);
    }

    [Test]
    public void OnlyTheSlotsOlderThanAMinuteFreeUp()
    {
        Burst("a", 5);
        _clock.Advance(TimeSpan.FromSeconds(30));
        Burst("a", 5);
        _clock.Advance(TimeSpan.FromSeconds(31));

        var allowed = Enumerable.Range(0, 10).Count(_ => _limiter.TryAcquire("a", out _));

        Assert.That(allowed, Is.EqualTo(5));
    }

    [Test]
    public void UsersWithNoRequestsInTheWindowAreForgotten()
    {
        Burst("a", 1);
        Burst("b", 1);
        _clock.Advance(TimeSpan.FromSeconds(120));

        _limiter.TryAcquire("c", out _);

        Assert.That(_limiter.TrackedUserCount, Is.EqualTo(1));
    }

    private void Burst(string user, int count)
    {
        for (var i = 0; i < count; i++)
        {
            _limiter.TryAcquire(user, out _);
        }
    }
}
