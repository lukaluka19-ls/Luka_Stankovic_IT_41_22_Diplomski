namespace Igraonica.Application.Abstractions;

// Tekuce vreme se uvek uzima preko ove apstrakcije, kako bi testovi mogli da ga podese.
public interface IDateTimeProvider
{
    DateTimeOffset UtcNow { get; }
}
