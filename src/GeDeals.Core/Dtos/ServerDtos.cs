namespace GeDeals.Core.Dtos;

// The owner's login, only in server mode (docs/PLAN_0.13.md, section 11.3). On this PC these routes do not exist.

/// <summary>The body of POST /api/login.</summary>
public sealed record LoginDto(string User, string Password);

/// <summary>The answer of GET /api/me: who is signed in.</summary>
public sealed record MeDto(string User);
