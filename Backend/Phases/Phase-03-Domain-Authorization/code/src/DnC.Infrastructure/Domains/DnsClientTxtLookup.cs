using DnC.Application.Domains;
using DnsClient;
using DnsClient.Protocol;

namespace DnC.Infrastructure.Domains;

/// <summary>Real DNS lookups with a short timeout: a slow or broken DNS server must not hang the request.</summary>
public sealed class DnsClientTxtLookup : IDnsTxtLookup
{
    private readonly LookupClient _client = new(new LookupClientOptions
    {
        Timeout = TimeSpan.FromSeconds(3),
        Retries = 1,
        UseCache = false, // the client just added the record; a cached "not found" would be wrong
        ThrowDnsErrors = false
    });

    public async Task<IReadOnlyList<string>> GetTxtRecordsAsync(string name, CancellationToken ct)
    {
        IDnsQueryResponse response;
        try
        {
            response = await _client.QueryAsync(name, QueryType.TXT, cancellationToken: ct);
        }
        catch (DnsResponseException ex)
        {
            throw new DnsLookupException("The DNS lookup failed.", ex);
        }

        if (response.HasError && response.Header.ResponseCode != DnsHeaderResponseCode.NotExistentDomain)
        {
            throw new DnsLookupException($"DNS answered {response.Header.ResponseCode}.");
        }

        // a TXT record can be split into several strings; join them back
        return response.Answers.OfType<TxtRecord>().Select(r => string.Concat(r.Text)).ToList();
    }
}
