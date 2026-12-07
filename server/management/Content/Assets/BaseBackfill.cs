using Tabletop.Geometry;

namespace Tabletop.Management.Content.Assets;

/// <summary>Refits every miniature uploaded before the web app guessed bases (migration 037): reads its GLB, and sets the published base
/// nearest where it meets the table (BaseFit), and a millimetre or centimetre scale when the stored one makes it no miniature's size.
/// Runs once at startup, a batch at a time, until none is left; a mesh that cannot be read keeps its base and is marked all the same.</summary>
public sealed class BaseBackfill(IAssetRepository assets, IBlobStore blobs, ILogger<BaseBackfill> log) : BackgroundService
{
    public const int Batch = 50;

    /// <summary>Refits one batch; the number refit or marked unreadable, zero when none is left.</summary>
    public async Task<int> RunBatch(CancellationToken ct)
    {
        var batch = await assets.Unfitted(Batch);
        foreach (var a in batch)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await using var read = await blobs.OpenRead(a.Key, ct);
                if (read is null) { await assets.MarkFitted(a.Id, null, null); continue; }
                using var bytes = new MemoryStream();
                await read.Content.CopyToAsync(bytes, ct);
                var fit = BaseFit.Fit(GlbPositions.Read(bytes.ToArray()), (a.Scale, a.Pitch, a.Yaw, a.Roll));
                await assets.MarkFitted(a.Id, fit.Base, fit.Scale);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogWarning(e, "Base backfill could not read asset {Asset}; its base is kept", a.Id);
                await assets.MarkFitted(a.Id, null, null);
            }
        }
        return batch.Count;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var total = 0;
            for (int n; (n = await RunBatch(stoppingToken)) > 0;) total += n;
            if (total > 0) log.LogInformation("Base backfill refit {Count} miniatures", total);
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { log.LogWarning(e, "Base backfill stopped; the next start carries on"); }
    }
}
