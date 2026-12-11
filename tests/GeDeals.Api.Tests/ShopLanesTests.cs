using GeDeals.Api.Worker;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeDeals.Api.Tests;

/// <summary>Shops are read side by side, with made-up readers and real time (docs/PLAN_MARKET.md, section 4.2).</summary>
public sealed class ShopLanesTests : IAsyncDisposable
{
    private readonly Shops _shops = new();
    private readonly ShopBoard _board = new();
    private readonly JobQueue _queue = new() { ReadsSites = true };
    private readonly ServiceProvider _services;
    private readonly ShopLanes _lanes;

    public ShopLanesTests()
    {
        _services = new ServiceCollection().AddSingleton<IShopReader>(_shops).AddSingleton<IShopPriceService>(_shops).AddSingleton<IShopTargetService>(_shops)
            .AddSingleton<IAlertService>(_shops).AddSingleton<IShopLookService>(_shops).AddSingleton<IFlipService>(_shops).AddSingleton<IChanceService>(_shops).BuildServiceProvider();
        _lanes = new(_services.GetRequiredService<IServiceScopeFactory>(), _board, _queue, new AbroadIdeas(TimeProvider.System), TimeProvider.System, NullLogger<ShopLanes>.Instance);
    }

    public async ValueTask DisposeAsync()
    {
        _shops.Hangs.TrySetCanceled();
        await _lanes.StopAsync(default);
        _lanes.Dispose();
        await _services.DisposeAsync();
    }

    private static async Task UntilAsync(Func<bool> done)
    {
        for (var i = 0; !done(); i++)
        {
            Assert.True(i < 500, "It never happens.");
            await Task.Delay(20);
        }
    }

    [Fact]
    public async Task One_site_that_throws_one_that_hangs_and_one_that_refuses_do_not_keep_five_others()
    {
        _shops.Add("throws", () => throw new InvalidOperationException("made up"));
        _shops.Add("hangs", () => _shops.Hangs.Task);
        _shops.Add("refuses", () => Task.CompletedTask, ok: false);
        foreach (var site in new[] { "a", "b", "c", "d", "e" })
            _shops.Add(site, () => Task.Delay(50));
        await _lanes.StartAsync(default);
        await Task.Delay(100);
        Assert.Empty(_shops.Began); // what was cut off the last time is not marked yet
        _board.SetReady();
        await UntilAsync(() => _shops.Judged.Count == 5);
        Assert.Equal(["a", "b", "c", "d", "e"], _shops.Judged.Order());
        Assert.Equal(["hangs"], _board.Busy);
        Assert.InRange(_shops.MostAtOnce, 2, ShopLanes.Most);
        Assert.Equal(1, _shops.MostJudgedAtOnce);
        Assert.Equal(8, _shops.Began.Distinct().Count());
    }

    [Fact]
    public async Task For_the_daily_copy_all_lanes_stop_and_go_on_after_it_and_what_they_brought_is_judged()
    {
        _shops.Add("hangs", () => _shops.Hangs.Task);
        _board.SetReady();
        await _lanes.StartAsync(default);
        await UntilAsync(() => _board.Busy.Count == 1);
        var busy = -1;
        await _board.WhileClosedAsync(async () =>
        {
            busy = _board.Busy.Count;
            _shops.Add("later", () => Task.CompletedTask);
            _queue.Wake();
            await Task.Delay(100);
            Assert.DoesNotContain("later", _shops.Began);
        }, default);
        Assert.Equal(0, busy);
        Assert.Contains("hangs", _shops.Judged);
        await UntilAsync(() => _shops.Judged.Contains("later"));
    }

    [Fact]
    public async Task What_could_not_be_judged_is_judged_by_the_worker()
    {
        _shops.Add("a", () => Task.CompletedTask);
        _shops.JudgingFails = true;
        Assert.True(await _lanes.ReadNextAsync(default));
        Assert.Equal(JobKind.ShopVerdicts, _queue.Take()!.Kind);
        Assert.Empty(_board.Busy);
        Assert.False(await _lanes.ReadNextAsync(default));
    }

    [Fact]
    public async Task A_message_that_fails_does_not_judge_every_price_again()
    {
        _shops.Add("a", () => Task.CompletedTask);
        _shops.TellingFails = true;
        Assert.True(await _lanes.ReadNextAsync(default));
        // The prices were judged; only the messages failed, and the chances were still checked.
        Assert.Equal(["a"], _shops.Judged);
        Assert.Equal(1, _shops.Told);
        Assert.Null(_queue.Take());
    }

    [Fact]
    public async Task Without_reading_sites_nothing_is_read_and_no_look_is_made()
    {
        _queue.ReadsSites = false;
        _shops.Add("a", () => Task.CompletedTask);
        _shops.Look = "look";
        _board.SetReady();
        await _lanes.StartAsync(default);
        await Task.Delay(100);
        Assert.Empty(_shops.Began);
        Assert.Equal("look", _shops.Look);
        _queue.ReadsSites = true;
        Assert.True(await _lanes.LookNextAsync(default));
        Assert.False(await _lanes.LookNextAsync(default));
    }

    private sealed class Shops : IShopReader, IShopPriceService, IShopTargetService, IAlertService, IShopLookService, IFlipService, IChanceService
    {
        private readonly Lock _lock = new();
        private readonly List<(string Site, Func<Task> Read, bool Ok)> _waiting = [];
        private readonly List<string> _sites = [];
        private int _now, _judging;

        public TaskCompletionSource Hangs { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<string> Began { get; } = [];
        public List<string> Judged { get; } = [];
        public int MostAtOnce { get; private set; }
        public int MostJudgedAtOnce { get; private set; }
        public bool JudgingFails { get; set; }
        public bool TellingFails { get; set; }
        public int Told { get; private set; }
        public string? Look { get; set; }

        public void Add(string site, Func<Task> read, bool ok = true)
        {
            lock (_lock)
                _waiting.Add((site, read, ok));
        }

        public Task<string?> NextUsAsync(CancellationToken ct) => Task.FromResult<string?>(null);

        public Task<string?> NextAsync(IReadOnlyCollection<string> busy, CancellationToken ct)
        {
            lock (_lock)
                return Task.FromResult(_waiting.Select(w => w.Site).FirstOrDefault(s => !busy.Contains(s)));
        }

        public async Task<int?> ReadAsync(string code, ICollection<long> products, CancellationToken ct)
        {
            (string Site, Func<Task> Read, bool Ok) site;
            lock (_lock)
            {
                site = _waiting.Single(w => w.Site == code);
                _waiting.Remove(site);
                Began.Add(code);
                MostAtOnce = Math.Max(MostAtOnce, ++_now);
                if (site.Ok)
                {
                    _sites.Add(code);
                    products.Add(_sites.Count - 1);
                }
            }
            try
            {
                if (code == "throws")
                    products.Clear();
                await site.Read().WaitAsync(ct);
            }
            finally
            {
                lock (_lock)
                    _now--;
            }
            return 1;
        }

        async Task IShopPriceService.RecalculateAsync(IReadOnlyCollection<long>? productIds, CancellationToken ct)
        {
            if (JudgingFails)
                throw new InvalidOperationException("made up");
            lock (_lock)
                MostJudgedAtOnce = Math.Max(MostJudgedAtOnce, ++_judging);
            await Task.Delay(10, ct);
            lock (_lock)
            {
                _judging--;
                Judged.AddRange(productIds!.Select(p => _sites[(int)p]));
            }
        }

        Task IShopTargetService.EvaluateAsync(CancellationToken ct) => Task.CompletedTask;
        Task IFlipService.TellAsync(CancellationToken ct) => TellingFails ? throw new InvalidOperationException("made up") : Task.CompletedTask;

        Task IChanceService.TellAsync(CancellationToken ct)
        {
            Told++;
            return TellingFails ? throw new InvalidOperationException("made up") : Task.CompletedTask;
        }
        Task<FlipsDto> IFlipService.ListAsync(CancellationToken ct) => throw new NotSupportedException();
        Task<FlipDto?> IFlipService.OneAsync(int id, CancellationToken ct) => throw new NotSupportedException();
        Task IAlertService.CheckHealthAsync(IReadOnlyList<int> runIds, CancellationToken ct) => Task.CompletedTask;
        Task IAlertService.TellSitesAsync(IReadOnlyList<string> newProblemSites, CancellationToken ct) => Task.CompletedTask;
        Task<string?> IShopLookService.NextAsync(CancellationToken ct) => Task.FromResult(Look);

        Task IShopLookService.ReadAsync(string code, CancellationToken ct)
        {
            Look = null;
            return Task.CompletedTask;
        }

        public bool TelegramConnected => false;
        public Task RecalculateDueAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task WriteListingsAsync(bool everything, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> FindsAreOldAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task StartAsync(Core.Entities.ShopTarget target, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<string, ShopRound>> RoundsAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<ShopPlannedDto?> PlannedAsync(string kindCode, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ShopCutDto>> CutAsync(string kindCode, CancellationToken ct) => throw new NotSupportedException();
        public Task<(string? Code, LookProblem? Problem)> BeginAsync(string address, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> AnswerAsync(string code, Core.Model.RulesAnswer answer, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> SaveAsync(string code, LookSaveDto input, CancellationToken ct) => throw new NotSupportedException();
        public Task<DeleteProblem?> DeleteAsync(string code, CancellationToken ct) => throw new NotSupportedException();
    }
}
