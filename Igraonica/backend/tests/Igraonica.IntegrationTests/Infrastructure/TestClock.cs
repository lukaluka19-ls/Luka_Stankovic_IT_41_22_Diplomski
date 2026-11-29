using Igraonica.Application.Abstractions;

namespace Igraonica.IntegrationTests.Infrastructure;

// Sat koji pocinje od stvarnog vremena, a test ga moze pomeriti unapred.
public class TestClock : IDateTimeProvider
{
    private TimeSpan _offset;

    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow + _offset;

    public DateOnly Today => DateOnly.FromDateTime(UtcNow.UtcDateTime);

    public void Advance(TimeSpan span) => _offset += span;

    public void Reset() => _offset = TimeSpan.Zero;
}
