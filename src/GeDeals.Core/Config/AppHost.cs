using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace GeDeals.Core.Config;

/// <summary>
/// The port and the database of this copy of the app (docs/PLAN_0.10.md, section 8.4). The real app has port 5080 and the database ge_deals. A copy beside it
/// gets another port (App:Port) and its own database (App:Database), and never starts on ge_deals.
/// </summary>
public static partial class AppHost
{
    public const int RealPort = 5080;
    public const string RealDatabase = "ge_deals";

    /// <summary>App:Port, or the environment variable App__Port. 5080 without it.</summary>
    public static int Port(IConfiguration configuration) => configuration["App:Port"] switch
    {
        null or "" => RealPort,
        var text when int.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out var port) && port is > 0 and < 65536 => port,
        _ => throw new InvalidOperationException("App:Port must be a number between 1 and 65535."),
    };

    /// <summary>Not the real app: no Telegram message, and never the database ge_deals.</summary>
    public static bool IsCopy(IConfiguration configuration) =>
        IsCopy(configuration, ServerMode.IsOn(configuration) && ServerMode.Passed(configuration, ProjectPaths.FindRootOrNull()));

    /// <summary>
    /// A server-mode app that passed its start checks is the real one (docs/PLAN_0.13.md, section 11.2). Every other start keeps the rule of 0.10: another
    /// port than 5080 is a copy, whatever App:Mode says.
    /// </summary>
    /// <param name="serverPassed">The result of <see cref="ServerMode.Passed"/>.</param>
    public static bool IsCopy(IConfiguration configuration, bool serverPassed) => !serverPassed && Port(configuration) != RealPort;

    /// <summary>
    /// The connection string of the secrets file, with only the name of the database replaced when App:Database is set, so that the password is never typed
    /// or shown. Never log the returned value.
    /// </summary>
    public static string ConnectionString(IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("Default") ?? throw new InvalidOperationException("ConnectionStrings:Default is missing in .secrets/appsettings.Local.json.");
        if (configuration["App:Database"] is not { Length: > 0 } name)
            return connection;
        if (!DatabaseName().IsMatch(name))
            throw new InvalidOperationException("App:Database must be a name of small letters, digits and _, such as ge_deals_copy.");
        return new NpgsqlConnectionStringBuilder(connection) { Database = name }.ConnectionString;
    }

    /// <summary>
    /// Null when the app may start on this database with this port. ge_deals belongs to the app on port 5080 only: a copy that believes it is on a copy but is
    /// on ge_deals would save, upgrade and repair the real database.
    /// </summary>
    public static string? Refusal(string connectionString, int port) =>
        new NpgsqlConnectionStringBuilder(connectionString).Database == RealDatabase && port != RealPort
            ? $"{RealDatabase} belongs to the app on port {RealPort}; set App__Database for a copy" : null;

    /// <summary>As <see cref="Refusal(string, int)"/>, except for a server-mode start that passed its checks: that one is the real app on its server.</summary>
    /// <param name="serverPassed">The result of <see cref="ServerMode.Passed"/>.</param>
    public static string? Refusal(string connectionString, int port, bool serverPassed) => serverPassed ? null : Refusal(connectionString, port);

    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$")]
    private static partial Regex DatabaseName();
}
