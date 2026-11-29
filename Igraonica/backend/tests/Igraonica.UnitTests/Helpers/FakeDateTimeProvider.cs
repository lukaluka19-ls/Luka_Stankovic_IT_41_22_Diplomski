using Igraonica.Application.Abstractions;

namespace Igraonica.UnitTests.Helpers;

// Sat koji se u testovima pomera rucno.
public class FakeDateTimeProvider(DateTimeOffset initial) : IDateTimeProvider
{
    public DateTimeOffset UtcNow { get; private set; } = initial;

    public void Advance(TimeSpan span) => UtcNow = UtcNow.Add(span);
}
