using Igraonica.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Igraonica.Infrastructure.BackgroundJobs;

// Na svakih sat vremena ponistava nepotvrdjene rezervacije kojima je istekao rok
// i oznacava kao odrzane potvrdjene rezervacije ciji je datum prosao.
public class ExpirationBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpirationBackgroundService> _logger;

    public ExpirationBackgroundService(IServiceScopeFactory scopeFactory, ILogger<ExpirationBackgroundService> logger)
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
                // Servisi koji rade sa bazom su scoped, pa posao pravi sopstveni opseg.
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IReservationService>();

                var expired = await service.ExpireOverdueReservationsAsync(stoppingToken);
                var completed = await service.CompleteOverdueReservationsAsync(stoppingToken);

                if (expired > 0 || completed > 0)
                    _logger.LogInformation("Ponisteno {Expired} isteklih rezervacija, zavrseno {Completed} proslava.",
                        expired, completed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Greska ne zaustavlja posao, pokusace ponovo u sledecem ciklusu.
                _logger.LogError(ex, "Greska pri obradi isteklih rezervacija.");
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
}
