using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;

namespace GeDeals.TestSupport;

/// <summary>
/// What the extension sends, recorded by web/tests/extension.test.ts from the page fixtures. The cards are made up there, the data inside the
/// pages is the one of the fixtures.
/// </summary>
internal static class PageImportBodies
{
    public static string Text(string site) => File.ReadAllText(Path.Combine(ProjectPaths.Root, "tests", "Shared", "PageImport", site + ".json"));

    public static PageImportInputDto Read(string site, bool store = true, bool? pricePage = false) =>
        JsonSerializer.Deserialize<PageImportInputDto>(Text(site), JsonDefaults.Api)! with { Store = store, PricePage = pricePage };
}
