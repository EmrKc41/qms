using System.Text.Json.Serialization;
using QualiTrack.Application.Abstractions;
using QualiTrack.Domain.Entities;

namespace QualiTrack.Infrastructure.Supabase;

public sealed class SupabaseCatalogRepository : ICatalogRepository
{
    private readonly SupabaseRestClient _api;
    public SupabaseCatalogRepository(SupabaseRestClient api) => _api = api;

    public async Task<IReadOnlyList<Project>> GetProjectsAsync(CancellationToken ct = default)
    {
        var rows = await _api.GetAsync<List<ProjectRow>>(
            "projects?select=*&is_active=eq.true&order=code", ct) ?? new();
        return rows.Select(r => new Project
        {
            Id = r.id, Code = r.code, Name = r.name,
            IsActive = r.is_active, CreatedAt = r.created_at,
        }).ToList();
    }

    public async Task<IReadOnlyList<Part>> GetPartsAsync(Guid projectId, CancellationToken ct = default)
    {
        var rows = await _api.GetAsync<List<PartRow>>(
            $"parts?select=*&project_id=eq.{projectId}&is_active=eq.true&order=reference_code", ct) ?? new();
        return rows.Select(r => new Part
        {
            Id = r.id, ProjectId = r.project_id, ReferenceCode = r.reference_code,
            TagNo = r.tag_no, PartNo = r.part_no, PartName = r.part_name,
            IsActive = r.is_active, CreatedAt = r.created_at,
        }).ToList();
    }

    public async Task<IReadOnlyList<DefectCatalogItem>> GetDefectsAsync(CancellationToken ct = default)
    {
        var rows = await _api.GetAsync<List<DefectRow>>(
            "defect_catalog?select=*&is_active=eq.true&order=label", ct) ?? new();
        return rows.Select(r => new DefectCatalogItem
        {
            Id = r.id, Code = r.code, Label = r.label, IsActive = r.is_active
        }).ToList();
    }

    public async Task<Guid> UpsertProjectAsync(Project p, CancellationToken ct = default)
    {
        var row = new ProjectRow(p.Id, p.Code, p.Name, p.IsActive, p.CreatedAt);
        await _api.InsertAsync<ProjectRow>("projects?on_conflict=code", row, ct);
        return p.Id;
    }

    public async Task<Guid> UpsertPartAsync(Part p, CancellationToken ct = default)
    {
        var row = new PartRow(p.Id, p.ProjectId, p.ReferenceCode, p.TagNo, p.PartNo, p.PartName, p.IsActive, p.CreatedAt);
        await _api.InsertAsync<PartRow>("parts?on_conflict=project_id,reference_code", row, ct);
        return p.Id;
    }

    public async Task<Guid> UpsertDefectAsync(DefectCatalogItem d, CancellationToken ct = default)
    {
        var row = new DefectRow(d.Id, d.Code, d.Label, d.IsActive);
        await _api.InsertAsync<DefectRow>("defect_catalog?on_conflict=code", row, ct);
        return d.Id;
    }

    public async Task DeactivateProjectAsync(Guid id, CancellationToken ct = default) =>
        await PatchAsync("projects", id, ct);

    public async Task DeactivatePartAsync(Guid id, CancellationToken ct = default) =>
        await PatchAsync("parts", id, ct);

    public async Task DeactivateDefectAsync(Guid id, CancellationToken ct = default) =>
        await PatchAsync("defect_catalog", id, ct);

    private async Task PatchAsync(string table, Guid id, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Patch, $"rest/v1/{table}?id=eq.{id}")
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { is_active = false }, options: SupabaseRestClient.Json),
        };
        using var resp = await _api.Http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
    }

    private sealed record ProjectRow(
        [property: JsonPropertyName("id")]         Guid id,
        [property: JsonPropertyName("code")]       string code,
        [property: JsonPropertyName("name")]       string name,
        [property: JsonPropertyName("is_active")]  bool is_active,
        [property: JsonPropertyName("created_at")] DateTime created_at);

    private sealed record PartRow(
        [property: JsonPropertyName("id")]              Guid id,
        [property: JsonPropertyName("project_id")]      Guid project_id,
        [property: JsonPropertyName("reference_code")]  string reference_code,
        [property: JsonPropertyName("tag_no")]          string? tag_no,
        [property: JsonPropertyName("part_no")]         string? part_no,
        [property: JsonPropertyName("part_name")]       string? part_name,
        [property: JsonPropertyName("is_active")]       bool is_active,
        [property: JsonPropertyName("created_at")]      DateTime created_at);

    private sealed record DefectRow(
        [property: JsonPropertyName("id")]        Guid id,
        [property: JsonPropertyName("code")]      string code,
        [property: JsonPropertyName("label")]     string label,
        [property: JsonPropertyName("is_active")] bool is_active);
}
