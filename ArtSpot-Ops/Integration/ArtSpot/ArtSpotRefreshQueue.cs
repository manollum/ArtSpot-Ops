using System.Threading.Channels;

namespace ArtSpot_Ops.Integration.ArtSpot;

public interface IArtSpotRefreshQueue
{
    void Enqueue(DateOnly date);
    ValueTask<DateOnly> DequeueAsync(CancellationToken cancellationToken);
}

public sealed class ArtSpotRefreshQueue : IArtSpotRefreshQueue
{
    private readonly Channel<DateOnly> channel = Channel.CreateBounded<DateOnly>(
        new BoundedChannelOptions(20)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

    public void Enqueue(DateOnly date) => channel.Writer.TryWrite(date);

    public ValueTask<DateOnly> DequeueAsync(CancellationToken cancellationToken) =>
        channel.Reader.ReadAsync(cancellationToken);
}

public sealed class ArtSpotRefreshWorker(
    IArtSpotRefreshQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ArtSpotRefreshWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var date = await queue.DequeueAsync(stoppingToken);
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<IArtSpotSyncService>();
                await service.RefreshFunctionsForDateAsync(date, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "No se pudo actualizar ArtSpot en segundo plano.");
            }
        }
    }
}
