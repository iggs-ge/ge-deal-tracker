using System.Text.Json;
using GeDeals.Collectors.Http;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

internal static class RunResult
{
    public static void Finish(this CollectionRun run, RunStatus status, StopReason reason, string? error = null) =>
        (run.Status, run.StopReason, run.Error) = (status, reason, string.Join(' ', new[] { run.Error, error }.OfType<string>()) is { Length: > 0 } text ? text : null);

    /// <summary>Turns an exception into a status and a short message without response text.</summary>
    public static void Finish(this CollectionRun run, Exception e, CancellationToken ct)
    {
        var page = run.FirstPage is null ? "" : $" Page {(run.LastPage ?? run.FirstPage - 1) + 1}.";
        var failed = run.ItemsSeen > 0 ? RunStatus.Partial : RunStatus.Failed;
        switch (e)
        {
            case SiteBlockedException:
                run.Finish(RunStatus.Blocked, StopReason.Blocked, e.Message);
                break;
            case DailyLimitException limit:
                run.Finish(limit.PageMissing ? RunStatus.Partial : RunStatus.Ok, StopReason.DailyLimit);
                break;
            case SiteWaitsException:
                run.Finish(RunStatus.Ok, StopReason.Blocked, e.Message);
                break;
            case UsWaitsException: // the US lane waits, or its hour or day is used up: the shop did nothing wrong
                run.Finish(RunStatus.Ok, StopReason.DailyLimit, e.Message);
                break;
            case SourceOffException:
                run.Finish(RunStatus.Interrupted, StopReason.Interrupted, e.Message);
                break;
            case OperationCanceledException when ct.IsCancellationRequested:
                run.Finish(RunStatus.Interrupted, StopReason.Interrupted);
                break;
            case SiteErrorException:
                run.Finish(failed, StopReason.Error, e.Message + page);
                break;
            case SiteTroubleException:
                run.Finish(failed, StopReason.Error, e.Message);
                break;
            case FormatException or JsonException:
                run.Finish(failed, StopReason.Error, "The answer had an unexpected format." + page);
                break;
            default:
                run.Finish(failed, StopReason.Error, $"Internal error ({e.GetType().Name})." + page);
                break;
        }
    }

    /// <summary>No answer of a site and no stop: an error of our own, which <see cref="Finish(CollectionRun, Exception, CancellationToken)"/> calls "Internal error".</summary>
    public static bool IsInternal(Exception e, CancellationToken ct) =>
        e is not (SiteBlockedException or DailyLimitException or SiteWaitsException or UsWaitsException or SourceOffException or SiteErrorException or SiteTroubleException or FormatException or JsonException)
        && !(e is OperationCanceledException && ct.IsCancellationRequested);
}
