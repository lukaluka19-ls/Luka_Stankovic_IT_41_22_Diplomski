using Igraonica.Application.Abstractions;
using Igraonica.Domain.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Igraonica.Infrastructure.BackgroundJobs;

// Na svakih 30 sekundi salje poruke koje cekaju u tabeli OutboxMessages.
// Ako slanje ne uspe, rezervacija ostaje sacuvana, a poruka se salje ponovo.
public class OutboxProcessorService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private const int BatchSize = 20;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxProcessorService> _logger;

    public OutboxProcessorService(IServiceScopeFactory scopeFactory, ILogger<OutboxProcessorService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Greska pri obradi poruka na cekanju.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var outbox = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();
        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clock = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>();

        var messages = await outbox.GetUnsentAsync(BatchSize, ct);
        if (messages.Count == 0)
            return;

        foreach (var message in messages)
        {
            try
            {
                await emailService.SendAsync(message.Recipient, message.Subject, message.Body, ct);
                message.MarkSent(clock.UtcNow);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.RegisterFailure(ex.Message);
                _logger.LogWarning(ex, "Neuspesno slanje poruke {MessageId}.", message.Id);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}
