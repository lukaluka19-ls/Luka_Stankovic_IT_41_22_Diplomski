using System.Collections.Concurrent;
using Igraonica.Application.Abstractions;

namespace Igraonica.IntegrationTests.Infrastructure;

// Umesto SMTP servera pamti poslate poruke. Kada je ShouldFail postavljeno, svako slanje baca izuzetak.
public class FakeEmailService : IEmailService
{
    public ConcurrentQueue<string> SentTo { get; } = new();

    public bool ShouldFail { get; set; }

    public Task SendAsync(string toAddress, string subject, string htmlBody, CancellationToken ct)
    {
        if (ShouldFail)
            throw new InvalidOperationException("SMTP server nije dostupan.");

        SentTo.Enqueue(toAddress);
        return Task.CompletedTask;
    }

    public void Reset()
    {
        ShouldFail = false;
        SentTo.Clear();
    }
}
