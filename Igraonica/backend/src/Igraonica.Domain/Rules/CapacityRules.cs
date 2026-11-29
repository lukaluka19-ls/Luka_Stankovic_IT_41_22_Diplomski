using Igraonica.Domain.Exceptions;

namespace Igraonica.Domain.Rules;

// Radnim danima najvise jedna proslava, vikendom najvise tri.
// Vrednosti kapaciteta dolaze iz konfiguracije (odeljak BusinessRules).
public static class CapacityRules
{
    public static bool IsWeekend(DateOnly date) =>
        date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    public static int GetDailyCapacity(DateOnly date, int weekdayCapacity, int weekendCapacity) =>
        IsWeekend(date) ? weekendCapacity : weekdayCapacity;

    public static void EnsureCapacityAvailable(DateOnly date, int existingCount,
        int weekdayCapacity, int weekendCapacity)
    {
        var capacity = GetDailyCapacity(date, weekdayCapacity, weekendCapacity);

        if (existingCount >= capacity)
            throw new CapacityExceededException(
                $"Za datum {date:dd.MM.yyyy.} vec postoji maksimalan broj " +
                $"rezervacija ({capacity}). Molimo izaberite drugi datum.");
    }
}
