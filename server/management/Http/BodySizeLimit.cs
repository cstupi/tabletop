namespace Tabletop.Management.Http;

/// <summary>Every request body is JSON (asset bytes go straight to the blob store), so none needs more than MaxBytes. A declared
/// Content-Length above it is refused before reading; a body without one is read up to MaxBytes + 1 into memory and refused when
/// it reaches past it. The refusal is 413. A game import carries a whole log, so its route takes up to ImportMaxBytes; a saved layout carries every
/// volume of its table, so its two writes take up to LayoutMaxBytes, over the largest draft the game server takes in one frame.</summary>
public sealed class BodySizeLimit(RequestDelegate next)
{
    public const long MaxBytes = 1024 * 1024;
    public const long LayoutMaxBytes = 4 * 1024 * 1024;
    public const long ImportMaxBytes = 64 * 1024 * 1024;

    public async Task InvokeAsync(HttpContext ctx)
    {
        var max = Limit(ctx.Request);
        if (ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } f) f.MaxRequestBodySize = max;
        if (ctx.Request.ContentLength is { } declared)
        {
            if (declared > max) { await TooLarge(ctx); return; }
        }
        else if (HasBody(ctx.Request))
        {
            var buffered = new MemoryStream();
            var chunk = new byte[16 * 1024];
            int n;
            while ((n = await ctx.Request.Body.ReadAsync(chunk, ctx.RequestAborted)) > 0)
            {
                if (buffered.Length + n > max) { await TooLarge(ctx); return; }
                buffered.Write(chunk, 0, n);
            }
            buffered.Position = 0;
            ctx.Request.Body = buffered;
            ctx.Request.ContentLength = buffered.Length;
        }
        await next(ctx);
    }

    public static long Limit(HttpRequest r) =>
        HttpMethods.IsPost(r.Method) && r.Path.Equals(Games.GameArchiveEndpoints.ImportPath, StringComparison.OrdinalIgnoreCase) ? ImportMaxBytes
        : IsLayoutWrite(r) ? LayoutMaxBytes : MaxBytes;

    /// <summary>POST /v1/layouts and PATCH /v1/layouts/{id}; the random table's request is small.</summary>
    private static bool IsLayoutWrite(HttpRequest r) => r.Path.StartsWithSegments("/v1/layouts", StringComparison.OrdinalIgnoreCase, out var rest)
        && (HttpMethods.IsPost(r.Method) && rest.Value is null or "" or "/" || HttpMethods.IsPatch(r.Method));

    private static bool HasBody(HttpRequest r) => r.Headers.TransferEncoding.Count > 0 || !(HttpMethods.IsGet(r.Method) || HttpMethods.IsHead(r.Method) || HttpMethods.IsDelete(r.Method) || HttpMethods.IsOptions(r.Method));

    private static Task TooLarge(HttpContext ctx) =>
        Results.Problem(title: "Request too large", detail: $"A request body is at most {Limit(ctx.Request):N0} bytes.", statusCode: StatusCodes.Status413PayloadTooLarge).ExecuteAsync(ctx);
}
