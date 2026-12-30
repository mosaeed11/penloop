using DnsClient;
using DnsClient.Protocol;
using Penloop.Domain.Entities;

namespace Penloop.Infrastructure.Services;

public enum DnsCheck { Match, NoMatch, LookupFailed }

public interface IDnsTxtLookup
{
    /// <returns>The TXT values, an empty list when there are none, or null when DNS did not answer.</returns>
    Task<IReadOnlyList<string>?> GetTxtAsync(string host, CancellationToken ct);
}

/// <summary>Proves that the client controls the domain: only its owner can add our token to its DNS.</summary>
public sealed class DnsVerificationService(IDnsTxtLookup dns)
{
    public static string RecordHost(string domain) => $"penloop-challenge.{domain}";

    public async Task<DnsCheck> CheckAsync(Website website, CancellationToken ct)
    {
        var values = await dns.GetTxtAsync(RecordHost(website.Domain), ct);
        if (values is null)
        {
            return DnsCheck.LookupFailed;
        }
        return values.Any(v => v.Trim() == website.DnsTxtToken) ? DnsCheck.Match : DnsCheck.NoMatch;
    }
}

public sealed class DnsTxtLookup : IDnsTxtLookup
{
    private readonly LookupClient _client = new(new LookupClientOptions
    {
        Timeout = TimeSpan.FromSeconds(3),
        Retries = 1,
        UseCache = false, // the client has just added the record, a cached "not found" would be wrong
        ThrowDnsErrors = false
    });

    public async Task<IReadOnlyList<string>?> GetTxtAsync(string host, CancellationToken ct)
    {
        try
        {
            var response = await _client.QueryAsync(host, QueryType.TXT, cancellationToken: ct);
            if (response.HasError && response.Header.ResponseCode != DnsHeaderResponseCode.NotExistentDomain)
            {
                return null;
            }

            // one TXT record can come in several pieces
            return response.Answers.OfType<TxtRecord>().Select(r => string.Concat(r.Text)).ToList();
        }
        catch (DnsResponseException)
        {
            return null;
        }
    }
}
