using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace Dalan.Relay.ClientApi;

/// <summary>
/// REL-87: the same JSON as <see cref="ApiJson.Ok"/>, compressed when the caller accepts it. Only the history uses it: there the same SVGs come
/// back in many messages. A middleware for the whole app would also hold back the live stream.
/// </summary>
internal sealed class CompressedJson<T>(T body) : IResult
{
    public async Task ExecuteAsync(HttpContext httpContext)
    {
        var compression = httpContext.RequestServices.GetRequiredService<IResponseCompressionProvider>();
        var provider = compression.CheckRequestAcceptsCompression(httpContext) ? compression.GetCompressionProvider(httpContext) : null;
        var response = httpContext.Response;
        response.ContentType = "application/json; charset=utf-8";
        response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptEncoding);
        if (provider is null)
        {
            await JsonSerializer.SerializeAsync(response.Body, body, ApiJson.Options, httpContext.RequestAborted);
            return;
        }

        response.Headers.ContentEncoding = provider.EncodingName;
        await using var compressed = provider.CreateStream(response.Body);
        await JsonSerializer.SerializeAsync(compressed, body, ApiJson.Options, httpContext.RequestAborted);
    }
}
