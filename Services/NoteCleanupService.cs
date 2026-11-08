using clipy.Services;
using Microsoft.EntityFrameworkCore;

namespace clipy.Services;

public class NoteCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<NoteCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupExpiredNotesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error occurred during expired note cleanup.");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task CleanupExpiredNotesAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();

        var now = DateTime.UtcNow;
        var expiredNotes = await db.Notes
            .Where(n => n.ExpiryDateUtc.HasValue && n.ExpiryDateUtc.Value <= now)
            .ToListAsync(cancellationToken);

        if (expiredNotes.Count == 0) return;

        logger.LogInformation("Found {Count} expired notes to clean up.", expiredNotes.Count);

        foreach (var note in expiredNotes)
        {
            if (!string.IsNullOrEmpty(note.FileName))
            {
                try
                {
                    await storage.DeleteAsync(note.FileName);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to delete file {FileName} for expired note {NoteCode}", note.FileName, note.Code);
                }
            }

            db.Notes.Remove(note);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

