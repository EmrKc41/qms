using QualiTrack.Application.DTOs;
using QualiTrack.Domain.Entities;

namespace QualiTrack.Application.Abstractions;

public interface IProductionRepository
{
    Task<Guid> InsertAsync(ProductionEntry entry, CancellationToken ct = default);
    Task       InsertManyAsync(IEnumerable<ProductionEntry> entries, CancellationToken ct = default);

    Task<IReadOnlyList<DailySummaryRow>> GetDailySummaryAsync(
        DateOnly day, Guid projectId, CancellationToken ct = default);

    Task<IReadOnlyList<ProductionEntry>> QueryAsync(
        DateOnly from, DateOnly to, Guid? projectId = null,
        int take = 1000, CancellationToken ct = default);
}

public interface ICatalogRepository
{
    Task<IReadOnlyList<Project>>           GetProjectsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Part>>              GetPartsAsync(Guid projectId, CancellationToken ct = default);
    Task<IReadOnlyList<DefectCatalogItem>> GetDefectsAsync(CancellationToken ct = default);

    Task<Guid> UpsertProjectAsync(Project p, CancellationToken ct = default);
    Task<Guid> UpsertPartAsync   (Part    p, CancellationToken ct = default);
    Task<Guid> UpsertDefectAsync (DefectCatalogItem d, CancellationToken ct = default);

    Task DeactivateProjectAsync(Guid id, CancellationToken ct = default);
    Task DeactivatePartAsync   (Guid id, CancellationToken ct = default);
    Task DeactivateDefectAsync (Guid id, CancellationToken ct = default);
}
