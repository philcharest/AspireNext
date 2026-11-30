using Microsoft.Extensions.Options;

namespace AspireNext.Auditor;

public class AuditWorker(IServiceScopeFactory scopes, IOptions<AuditOptions> options, ILogger<AuditWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = options.Value;
        using var timer = new PeriodicTimer(opts.Interval);

        if (!opts.RunOnStartup && !await timer.WaitForNextTickAsync(stoppingToken))
            return;

        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var run = await scope.ServiceProvider.GetRequiredService<AuditService>().RunAsync(stoppingToken);
                logger.LogInformation("Audit run {RunId} {Status}: {Checked} checked, {Flagged} flagged",
                    run.Id, run.Status, run.ImagesChecked, run.ImagesFlagged);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Audit run crashed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
