using System;
using System.Text.Json.Serialization.Metadata;
using Soenneker.Domainr.Client.Abstract;
using Soenneker.Domainr.Util.Abstract;
using Soenneker.Domainr.Util.Responses;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Soenneker.Domainr.Util.Requests;
using Soenneker.Extensions.ValueTask;
using Soenneker.Extensions.Object;

namespace Soenneker.Domainr.Util;

/// <inheritdoc cref="IDomainrUtil" />
public sealed class DomainrUtil : IDomainrUtil
{
    private readonly IDomainrClientUtil _clientUtil;

    public DomainrUtil(IDomainrClientUtil clientUtil)
    {
        _clientUtil = clientUtil;
    }

    public ValueTask<DomainrSearchResponse?> Search(DomainrSearchRequest request, CancellationToken cancellationToken = default)
    {
        return Send("search", request, DomainrJsonContext.Default.DomainrSearchRequest, DomainrJsonContext.Default.DomainrSearchResponse, cancellationToken);
    }

    public ValueTask<DomainrStatusResponse?> Status(DomainrStatusRequest request, CancellationToken cancellationToken = default)
    {
        return Send("status", request, DomainrJsonContext.Default.DomainrStatusRequest, DomainrJsonContext.Default.DomainrStatusResponse, cancellationToken);
    }

    public ValueTask<DomainrRegisterResponse?> Register(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        return Send("register", request, DomainrJsonContext.Default.RegisterRequest, DomainrJsonContext.Default.DomainrRegisterResponse, cancellationToken);
    }

    private async ValueTask<T?> Send<TRequest, T>(string path, TRequest request, JsonTypeInfo<TRequest> requestType,
        JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken) where TRequest : class
    {
        string endpoint = BuildEndpoint(path, request, requestType);
        HttpClient client = await _clientUtil.Get(cancellationToken).NoSync();
        using HttpResponseMessage response = await client.GetAsync(endpoint, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync(typeInfo, cancellationToken).ConfigureAwait(false);
    }

    private static string BuildEndpoint<TRequest>(string path, TRequest request, JsonTypeInfo<TRequest> requestType) where TRequest : class
    {
        if (request is DomainrStatusRequest { Domain: { } domain })
            return "status?domain=" + Uri.EscapeDataString(domain);

        Span<char> buffer = stackalloc char[512];
        path.AsSpan().CopyTo(buffer);
        int length = path.Length;

        if (request is DomainrSearchRequest { Query: { } query } search &&
            Append(buffer, ref length, "?query=", query) &&
            Append(buffer, ref length, "&location=", search.Location) &&
            Append(buffer, ref length, "&registrar=", search.Registrar) &&
            Append(buffer, ref length, "&defaults=", search.Defaults) &&
            Append(buffer, ref length, "&keywords=", search.Keywords))
            return new string(buffer[..length]);

        if (request is RegisterRequest { Domain: { } registrationDomain } registration &&
            Append(buffer, ref length, "?domain=", registrationDomain) &&
            Append(buffer, ref length, "&registrar=", registration.Registrar))
            return new string(buffer[..length]);

        // Preserve the serializer's handling of oversized queries and missing required fields.
        return path + request.ToQueryString(requestType);
    }

    private static bool Append(Span<char> buffer, ref int length, ReadOnlySpan<char> prefix, string? value)
    {
        if (value is null)
            return true;

        if (!prefix.TryCopyTo(buffer[length..]))
            return false;

        length += prefix.Length;
        if (!Uri.TryEscapeDataString(value, buffer[length..], out int written))
            return false;

        length += written;
        return true;
    }
}
