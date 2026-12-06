using System.Text.Json.Nodes;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>
/// Electronics and appliances. A list shows its first 16 products and has no second page, so many small lists are read, and no accessories.
/// The outlet is left out: nobody knows if those things are new. "barCode" there is a number of the shop and no barcode.
/// </summary>
internal sealed class AltaConnector : IShopConnector
{
    private const string Site = "https://alta.ge", Promotions = "promotions/1";

    public string SourceCode => SourceCodes.Alta;

    /// <summary>From the menu of the first page of the site (4 December 2026). What was empty in the app comes first, then what falls most at pricechek.ge.</summary>
    public IReadOnlyList<ShopList> Lists { get; } =
    [
        new(Promotions, "tech", 15, Daily: true, Partial: true),
        .. Of("tvs", 16, "televizorebi-da-audio-sistemebi/televizori-c88s"),
        .. Of("laptops", 17, "kompiuteruli-teqnika-da-aqsesuarebi/noutbuqi-c34s", "geimingi/geiming-leptopi-c110s"),
        .. Of("monitors", 18, "kompiuteruli-teqnika-da-aqsesuarebi/monitori-c49s", "geimingi/geiming-monitori-c248s"),
        .. Of("fridges", 19, "mskhvili-sayofackhovrebo-teqnika/macivari-c135s"),
        .. Of("washing-machines", 20, "mskhvili-sayofackhovrebo-teqnika/sareckhi-manqana-c136s", "mskhvili-sayofackhovrebo-teqnika/sashrobi-manqana-c137s"),
        .. Of("air-conditioners", 21, "klimaturi-teqnika/kondicioneri-c147t", "klimaturi-teqnika/portatuli-kondicioneri-c251t"),
        .. Of("vacuum-cleaners", 22, "sakhlis-da-ezos-movla/mtversasruti-c181s", "sakhlis-da-ezos-movla/roboti-mtversasruti-c183s", "sakhlis-da-ezos-movla/mopi-da-iatakis-satsmendi-c286s"),
        .. Of("small-appliances", 23,
            "yavis-moyvarultatvis/yavis-aparati-c269t", "yavis-moyvarultatvis/yavis-madughara-c270t", "yavis-moyvarultatvis/yavis-safqvavi-c271t", "yavis-moyvarultatvis/rdzis-amomyvani-c219t",
            "samzareulos-tsvrili-teqnika/eleqtro-ghumeli-c157t", "samzareulos-tsvrili-teqnika/blenderi-da-choperi-c160t", "samzareulos-tsvrili-teqnika/puris-sackhobi-c161t",
            "samzareulos-tsvrili-teqnika/miqseri-c162t", "samzareulos-tsvrili-teqnika/multi-sakharshi-c163t", "samzareulos-tsvrili-teqnika/sendvich-meiqeri-c255t",
            "samzareulos-tsvrili-teqnika/vaflis-meiqeri-c267t", "samzareulos-tsvrili-teqnika/slash-meiqeri-c293t", "samzareulos-tsvrili-teqnika/tosteri-c165t",
            "samzareulos-tsvrili-teqnika/picis-sackhobi-c261t", "samzareulos-tsvrili-teqnika/grili-c166t", "samzareulos-tsvrili-teqnika/tsvensatsuri-c167t",
            "samzareulos-tsvrili-teqnika/chiris-aparati-c169t", "samzareulos-tsvrili-teqnika/yinulis-aparati-c170t", "samzareulos-tsvrili-teqnika/fris-aparati-c171t",
            "samzareulos-tsvrili-teqnika/ghvinis-gasakhsneli-c172t", "samzareulos-tsvrili-teqnika/samzareulos-sastsori-c173t", "samzareulos-tsvrili-teqnika/slaiseri-c217t",
            "tsvrili-saojakho-teqnika/aerogrili-c158s", "tsvrili-saojakho-teqnika/mikrotalghuri-ghumeli-c156s", "tsvrili-saojakho-teqnika/eleqtro-chaidani-c168s",
            "tsvrili-saojakho-teqnika/samzareulos-kombaini-c159s", "tsvrili-saojakho-teqnika/khorcsakepi-c164s", "sakhlis-da-ezos-movla/uto-c185s", "sakhlis-da-ezos-movla/ortqlit-mtsmendavi-c276s",
            "chasashenebeli-teqnika/chasashenebeli-mikrotalghuri-c144t", "chasashenebeli-teqnika/chasashenebeli-yavis-aparati-c145t"),
        .. Of("audio", 24,
            "audio-sistemebi/party-dinamiki-c97t", "audio-sistemebi/saundbari-c96t", "audio-sistemebi/firsakravi-c98t", "mobiluri-telefonis-aqsesuarebi/portatuli-dinamiki-c23t",
            "kompiuteris-aqsesuarebi/kompiuteris-dinamiki-c74t", "yursasmenebi/usadeno-yursasmenebi-c22s", "yursasmenebi/buds-c308s", "yursasmenebi/sadeniani-yursasmenebi-c300s",
            "yursasmenebi/kompiuteris-yursasmeni-c212s", "yursasmenebi/sabavshvo-yursasmeni-c201s"),
        .. Of("cameras", 25, "foto-da-video/cifruli-kamera-c122s", "foto-da-video/video-kamera-c129s", "foto-da-video/eqshen-kamera-c130s", "chkviani-sakhli/chkviani-kamera-c195s"),
        .. Of("phones", 26,
            "mobiluri-telefonebi/samsung-galaxy-s26-s26-ultra-s26-plus-c298t", "mobiluri-telefonebi/iphone-18-pro-c326t", "mobiluri-telefonebi/iphone-18-pro-max-c327t",
            "mobiluri-telefonebi/iphone-duo-c328t", "mobiluri-telefonebi-da-aqsesuarebi/mobiluri-telefonebi-c16s"),
        .. Of("tablets", 27, "kompiuteruli-teqnika-da-aqsesuarebi/tabi-c41s", "mshobeli-da-bavshvi/sabavshvo-tabi-c200s"),
        .. Of("smart-watches", 28, "mobiluri-telefonebi-da-aqsesuarebi/smart-saatebi-c17s", "mshobeli-da-bavshvi/sabavshvo-chkviani-saati-c203s"),
        .. Of("dishwashers", 29, "mskhvili-sayofackhovrebo-teqnika/churchlis-sareckhi-manqana-c138s"),
        .. Of("cookers", 30,
            "mskhvili-sayofackhovrebo-teqnika/gazqura-c139s", "mskhvili-sayofackhovrebo-teqnika/gamtsovi-c283s", "chasashenebeli-teqnika/chasashenebeli-eleqtro-ghumeli-c141t",
            "chasashenebeli-teqnika/chasashenebeli-qura-c142t", "chasashenebeli-teqnika/chasashenebeli-gamtsovi-c143t"),
        .. Of("heaters", 31, "klimaturi-teqnika/gazis-gamatbobeli-c148t", "klimaturi-teqnika/eleqtro-gamatbobeli-c149t"),
        .. Of("appliances", 32,
            "klimaturi-teqnika/haeris-gamtsmendi-damatenianebeli-c150t", "klimaturi-teqnika/gamagrilebeli-c151t", "klimaturi-teqnika/ventilatori-c152t",
            "sakhlis-da-ezos-movla/maghali-tsnevit-mreckhavi-c184s", "sakhlis-da-ezos-movla/shushis-satsmendi-c254s",
            "tavis-movla/tmis-uto-c191s", "tavis-movla/tmis-feni-c189s", "tavis-movla/tmis-sakhvevi-c190s", "tavis-movla/epilatori-c192s", "tavis-movla/eleqtro-jagrisebi-irigatorebi-c193s",
            "tavis-movla/trimeri-c188s", "tavis-movla/sastsori-c194s", "tavis-movla/masazhori-c264s", "tavis-movla/kanis-movla-c295s", "tavis-movla/tsversaparsi-c187s"),
        .. Of("desktops", 33, "kompiuteruli-teqnika-da-aqsesuarebi/sistemuri-bloki-c48s", "kompiuteruli-teqnika-da-aqsesuarebi/paneluri-kompiuteri-all-in-one-c47s", "pc-geimingi/geiming-sistemuri-bloki-c111t"),
        .. Of("computer-parts", 34,
            "pc-komponentebi/procesori-c53t", "pc-komponentebi/video-barati-c54t", "pc-komponentebi/deda-dafa-c52t", "pc-komponentebi/operatiuli-mekhsiereba-ram-c55t",
            "pc-komponentebi/mekhsiereba-ssd-hdd-c56t", "pc-komponentebi/kvebis-bloki-c58t"),
        .. Of("printers", 35, "bechdva-da-kopireba/printeri-c62t", "bechdva-da-kopireba/skaneri-c63t"),
        .. Of("game-consoles", 36,
            "satamasho-konsolebi/playstation-c100t", "satamasho-konsolebi/xbox-c103t", "satamasho-konsolebi/nintendo-switch-c106t", "satamasho-konsolebi/portatuli-konsolebi-c108t",
            "satamasho-konsolebi/meta-vr-satvale-c215t"),
        .. Of("video-games", 37, "satamasho-konsolebi/playstation-is-tamashebi-c102t", "satamasho-konsolebi/xbox-is-tamashebi-c105t"),
        .. Of("tech", 38,
            "qseluri-motsyobilobebi/routeri-c67t", "televizorebi-da-audio-sistemebi/proeqtori-c93s", "foto-da-video/droni-c131s", "kvebis-tsyaroebi/utsyveti-kvebis-tsyaro-ups-c86t",
            "kvebis-tsyaroebi/portatuli-eleqtro-sadguri-c277t"),
        .. Of("e-scooters", 39, "eleqtro-transporti/eleqtro-skuteri-c238s"), .. Of("bicycles", 40, "eleqtro-transporti/eleqtro-velosipedi-c239s"),
        .. Of("fitness", 41, "tavis-movla/sarbeni-biliki-c241s"),
    ];

    private static IEnumerable<ShopList> Of(string kind, int rank, params string[] paths) => paths.Select(p => new ShopList(p, kind, rank));

    public string PathOf(ShopList list, int page) => "/" + list.Key;

    public ShopPage Read(ShopList list, int page, string body)
    {
        var data = Json.ParseNextData(body).At("props", "pageProps");
        var (rows, count) = list.Key == Promotions ? (data.At("initialSaleData", "items"), null) : (data.At("initialListingData", "products"), data.At("initialListingData", "productsCount").Number());
        if (rows is not JsonArray products || (list.Key == Promotions ? products.Count == 0 : count is null || (products.Count == 0 && count > 0)))
            throw new FormatException("The page has no products.");
        var drafts = products.OfType<JsonObject>().Select(ToDraft).ToList(); // an empty category is a normal answer
        return new([.. drafts.OfType<ShopDraft>().DistinctBy(d => d.ExternalId)], TotalPages: 1, Skipped: drafts.Count(d => d is null)) { Cut = list.Key == Promotions || count > products.Count };
    }

    private static ShopDraft? ToDraft(JsonObject row)
    {
        if ((row["id"].Text(), row["name"].Text(), row["price"].Number()) is not ({ } id, { } name, { } price))
            return null;
        return new(id, Cards.Text(name) ?? name, price)
        {
            ShopCode = SourceCodes.Alta, OldPrice = row["previousPrice"].Number(), Url = row["route"].Text() is { } route ? Cards.Link(Site, "/" + route) : null,
            SiteKind = row["categoryName"].Text(), Brand = row["brandName"].Text(),
            Stock = row["disableBuyButton"].Flag() == true ? ShopStock.SoldOut : row["storageQuantity"].Number() switch { null => ShopStock.Unknown, <= 0 => ShopStock.SoldOut, _ => ShopStock.InStock },
        };
    }
}
