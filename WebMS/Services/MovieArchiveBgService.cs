using Microsoft.EntityFrameworkCore;
using WebMS.Models.Enums;

public class MovieArchiveWorker (IServiceScopeFactory scopeFactory) : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(1);    // 1 min run 1 time

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(ScanInterval);

        try
        {
            // once app start, check for one time.
            await ArchiveExpiredMoviesAsync(stoppingToken);

            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await ArchiveExpiredMoviesAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // app shutdown
        }
    }

    private async Task ArchiveExpiredMoviesAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DB>();

            var now = DateTime.Now;

            // Find expired movies.
            var expired = await db.Movies
                .Where(m =>
                    m.RunEndAt != null &&
                    m.RunEndAt <= now &&
                    m.Status != MovieStatus.Archived)
                .ToListAsync(ct);

            if (expired.Count == 0)
                return;

            // Update movie
            foreach (var m in expired)
            {
                m.Status = MovieStatus.Archived;
            }

            // Save all changes.
            await db.SaveChangesAsync(ct);

            Console.WriteLine(
                $"Archived {expired.Count} expired movie(s).");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine("Failed to archive expired movies. Error: " + ex.Message);
        }
    }
}