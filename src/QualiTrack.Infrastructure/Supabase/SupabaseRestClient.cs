using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using QualiTrack.Infrastructure.Configuration;

namespace QualiTrack.Infrastructure.Supabase;

/// <summary>
/// Thin PostgREST / Storage wrapper.  Keeps a single shared HttpClient with
/// the publishable key on every request and Bearer auth when a JWT is set.
/// </summary>
public sealed class SupabaseRestClient
{
    public  static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http;
    private readonly SupabaseOptions _opt;

    public SupabaseRestClient(HttpClient http, IOptions<SupabaseOptions> options)
    {
        _opt  = options.Value;
        _http = http;
        _http.BaseAddress = new Uri(_opt.Url.TrimEnd('/') + "/");
        _http.DefaultRequestHeaders.Add("apikey", _opt.PublishableKey);
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _opt.PublishableKey);
        _http.DefaultRequestHeaders.Accept.Add(new("application/json"));
    }

    public SupabaseOptions Options => _opt;
    public HttpClient      Http    => _http;

    // ---------- PostgREST helpers --------------------------------------

    public async Task<T?> GetAsync<T>(string path, CancellationToken ct)
    {
        using var resp = await _http.GetAsync($"rest/v1/{path}", ct);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<T>(Json, ct);
    }

    public async Task<T?> RpcAsync<T>(string fn, object args, CancellationToken ct)
    {
        using var resp = await _http.PostAsJsonAsync($"rest/v1/rpc/{fn}", args, Json, ct);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<T>(Json, ct);
    }

    public async Task<T?> InsertAsync<T>(string table, object body, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"rest/v1/{table}")
        {
            Content = JsonContent.Create(body, options: Json),
        };
        req.Headers.Add("Prefer", "return=representation");
        using var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var list = await resp.Content.ReadFromJsonAsync<List<T>>(Json, ct);
        return list is { Count: > 0 } ? list[0] : default;
    }
}
