using System.Net;
using System.Text;
using DesktopPet.Application.Chat;

namespace DesktopPet.Infrastructure.Chat;

internal static class ProviderHttpSupport
{
    public const int MaximumResponseBytes = 1024 * 1024;

    public static Uri CreateEndpoint(
        Uri baseUri,
        string relativePath)
    {
        ArgumentNullException.ThrowIfNull(baseUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        var normalizedBase =
            new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/");
        return new Uri(normalizedBase, relativePath.TrimStart('/'));
    }

    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient httpClient,
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new ModelProviderException(
                ProviderFailureKind.Unavailable,
                "provider_unreachable",
                exception);
        }
    }

    public static void EnsureSuccess(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var (failureKind, statusCode) = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                (ProviderFailureKind.Authentication, "authentication_failed"),
            HttpStatusCode.TooManyRequests =>
                (ProviderFailureKind.RateLimited, "rate_limited"),
            _ =>
                (ProviderFailureKind.Unavailable,
                    $"provider_http_{(int)response.StatusCode}"),
        };
        throw new ModelProviderException(failureKind, statusCode);
    }

    public static async Task<string> ReadBoundedTextAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (
            response.Content.Headers.ContentLength >
            MaximumResponseBytes
        )
        {
            throw new ModelProviderException(
                ProviderFailureKind.InvalidResponse,
                "response_too_large");
        }

        await using var responseStream =
            await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            var read = await responseStream.ReadAsync(
                chunk,
                cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > MaximumResponseBytes)
            {
                throw new ModelProviderException(
                    ProviderFailureKind.InvalidResponse,
                    "response_too_large");
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(
            buffer.GetBuffer(),
            0,
            checked((int)buffer.Length));
    }

    public static StringContent CreateJsonContent(string json)
    {
        return new StringContent(
            json,
            Encoding.UTF8,
            "application/json");
    }
}
