using GeDeals.Core.Dtos;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// The tag "Goes fast" or "Goes slow" on idea rows (docs/PLAN_0.13.md, section 5.1): only when the kind has that verdict, with its numbers. Added to the
/// answers as they leave, so no idea rule changes.
/// </summary>
internal static class GoneTags
{
    public static ResellIdeaDto Tag(ResellIdeaDto idea, IReadOnlyDictionary<string, GoneSpeedDto> speeds) => idea with { Speed = speeds.GetValueOrDefault(idea.Line.Kind) };

    public static ResellIdeasDto Tag(ResellIdeasDto ideas, IReadOnlyDictionary<string, GoneSpeedDto> speeds) =>
        speeds.Count == 0 ? ideas : ideas with { Ideas = [.. ideas.Ideas.Select(i => Tag(i, speeds))], ToCheck = [.. ideas.ToCheck.Select(i => Tag(i, speeds))] };

    public static BudgetDto Tag(BudgetDto budget, IReadOnlyDictionary<string, GoneSpeedDto> speeds) =>
        speeds.Count == 0 ? budget : budget with { Lines = [.. budget.Lines.Select(l => l with { Idea = Tag(l.Idea, speeds) })] };

    public static NicheDto Tag(NicheDto niche, IReadOnlyDictionary<string, GoneSpeedDto> speeds) => niche with { Speed = speeds.GetValueOrDefault(niche.KindCode) };

    public static NichesDto Tag(NichesDto niches, IReadOnlyDictionary<string, GoneSpeedDto> speeds) =>
        speeds.Count == 0 ? niches : niches with
        {
            Begin = [.. niches.Begin.Select(n => Tag(n, speeds))], Watch = [.. niches.Watch.Select(n => Tag(n, speeds))], Early = [.. niches.Early.Select(n => Tag(n, speeds))],
        };
}
