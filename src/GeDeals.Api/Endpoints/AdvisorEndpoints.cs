using GeDeals.Core.Contracts;

namespace GeDeals.Api.Endpoints;

/// <summary>Normal prices and their history.</summary>
internal static class AdvisorEndpoints
{
    public static void MapAdvisor(this RouteGroupBuilder api)
    {
        api.MapGet("/market/groups", async (string? category, string? q, IAdvisorService advisor, int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        {
            var check = new Validation();
            check.Category(category);
            check.OptionalText(q, "q");
            check.Page(page, pageSize);
            return check.Failed ? check.Problem() : Results.Ok(await advisor.GetMarketGroupsAsync(category, q, page, pageSize, ct));
        });

        api.MapGet("/market/groups/{id:int}", async (int id, IAdvisorService advisor, int days = 180, CancellationToken ct = default) =>
        {
            var check = new Validation();
            check.Range(days, 1, 3650, "days");
            if (check.Failed)
                return check.Problem();
            return await advisor.GetMarketGroupAsync(id, days, ct) is { } group ? Results.Ok(group) : Results.NotFound();
        });
    }
}
