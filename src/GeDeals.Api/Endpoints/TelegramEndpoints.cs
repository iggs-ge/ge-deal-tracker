using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using Microsoft.Extensions.Configuration;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// Messages on the phone through the owner's own Telegram bot (docs/PLAN_0.13.md, section 7.3). The token is never in an answer. On a copy every change
/// answers 409, as the keys of sources abroad do.
/// </summary>
internal static class TelegramEndpoints
{
    public const string CopyText = "Only in the real app on port 5080.";

    public static void MapTelegram(this RouteGroupBuilder api)
    {
        var telegram = api.MapGroup("/telegram");
        telegram.MapGet("", (ITelegramService service, CancellationToken ct) => service.GetAsync(ct));
        telegram.MapPut("/token", async (TelegramTokenInputDto input, ITelegramService service, IConfiguration configuration, CancellationToken ct) =>
        {
            if (AppHost.IsCopy(configuration))
                return Copy();
            var (outcome, name) = await service.SaveTokenAsync(input.Token ?? "", ct);
            return outcome switch
            {
                TelegramTokenOutcome.Works => Results.Ok(new TelegramBotDto(name!)),
                TelegramTokenOutcome.Form => Validation.Refused("form", "This does not look like a bot token.", StatusCodes.Status400BadRequest),
                TelegramTokenOutcome.Refused => Validation.Refused("refused", "Telegram refused this token.", StatusCodes.Status400BadRequest),
                _ => Validation.Refused("unreachable", "Telegram could not be reached.", StatusCodes.Status502BadGateway),
            };
        });
        telegram.MapPost("/link", (ITelegramService service, IConfiguration configuration) =>
            AppHost.IsCopy(configuration) ? Copy()
            : service.StartLink() is { } link ? Results.Ok(link)
            : Validation.Conflict("noToken", "Save the token of your bot first."));
        telegram.MapGet("/link", (ITelegramService service) => service.LinkState());
        telegram.MapPost("/webhook-off", async (ITelegramService service, IConfiguration configuration, CancellationToken ct) =>
            AppHost.IsCopy(configuration) ? Copy()
            : await service.WebhookOffAsync(ct) ? Results.NoContent()
            : Validation.Refused("unreachable", "Telegram did not switch it off. Try again.", StatusCodes.Status502BadGateway));
        telegram.MapPut("/kinds", async (TelegramKindsDto input, ITelegramService service, IConfiguration configuration, CancellationToken ct) =>
        {
            if (AppHost.IsCopy(configuration))
                return Copy();
            var check = new Validation();
            check.Check(input.Kinds is not null && input.Kinds.All(Enum.IsDefined), "kinds", "Choose from the list.");
            check.Check(PhoneSettings.PerDayChoices.Contains(input.PerDay), "perDay", "Choose 10, 20 or 50.");
            if (check.Failed)
                return check.Problem();
            return await service.SetKindsAsync(input, ct) ? Results.Ok(await service.GetAsync(ct))
                : Validation.Refused("notLinked", "Save the token and link your chat first.", StatusCodes.Status400BadRequest);
        });
        telegram.MapPost("/test", async (ITelegramService service, IConfiguration configuration, CancellationToken ct) =>
            AppHost.IsCopy(configuration) ? Copy() : await service.TestAsync(ct) is { } error ? Results.Ok(new TelegramTestDto(false, error)) : Results.Ok(new TelegramTestDto(true, null)));
        telegram.MapDelete("", async (ITelegramService service, IConfiguration configuration, CancellationToken ct) =>
        {
            if (AppHost.IsCopy(configuration))
                return Copy();
            await service.RemoveAsync(ct);
            return Results.NoContent();
        });
    }

    private static IResult Copy() => Validation.Conflict("copy", CopyText);
}
