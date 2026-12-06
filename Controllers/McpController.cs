using System.Text.Json;
using JobHuntHQ.Data;
using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobHuntHQ.Controllers;

/// <summary>
/// Minimal read-only Model Context Protocol (MCP) Streamable HTTP bridge
/// (JOBHUNT-5). Feature-flagged OFF by default (<c>FeatureFlags:McpBridgeEnabled</c>).
/// Authenticates via existing personal <c>Bearer jhq_…</c> API v1 tokens and
/// enforces strict per-tool scope checks + per-user tenant isolation.
/// </summary>
[ApiController]
[Route("mcp")]
public class McpController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly ApplicationDbContext _context;
    private readonly InterviewPacketService _interviewPacket;
    private readonly IConfiguration _config;
    private readonly ILogger<McpController> _logger;

    public McpController(
        ApplicationDbContext context,
        InterviewPacketService interviewPacket,
        IConfiguration config,
        ILogger<McpController> logger)
    {
        _context = context;
        _interviewPacket = interviewPacket;
        _config = config;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> HandleRpc([FromBody] JsonElement body)
    {
        if (!_config.GetValue<bool>("FeatureFlags:McpBridgeEnabled"))
        {
            return NotFound();
        }

        var (token, authError) = await AuthorizeReadTokenAsync();
        if (authError is not null)
        {
            return authError;
        }

        if (body.ValueKind != JsonValueKind.Object)
        {
            return Ok(RpcError(null, -32600, "Invalid JSON-RPC request object."));
        }

        object? id = body.TryGetProperty("id", out var idEl) ? ExtractId(idEl) : null;
        var method = body.TryGetProperty("method", out var mEl) && mEl.ValueKind == JsonValueKind.String
            ? mEl.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(method))
        {
            return Ok(RpcError(id, -32600, "Missing JSON-RPC method."));
        }

        switch (method)
        {
            case "notifications/initialized":
                return Accepted();

            case "ping":
                return Ok(RpcResult(id, new { }));

            case "initialize":
                return Ok(RpcResult(id, new
                {
                    protocolVersion = "2024-11-05",
                    capabilities = new { tools = new { } },
                    serverInfo = new { name = "jobmise-mcp", version = "0.3.0" }
                }));

            case "tools/list":
                return Ok(RpcResult(id, new
                {
                    tools = new object[]
                    {
                        new
                        {
                            name = "list_applications",
                            description = "List the authenticated user's tracked job applications in JobMise (read-only).",
                            annotations = new { readOnlyHint = true, destructiveHint = false },
                            inputSchema = new
                            {
                                type = "object",
                                properties = new
                                {
                                    status = new { type = "string", description = "Optional status filter (Saved, Applied, Screening, Interview, Offer, Rejected, Ghosted, Withdrawn)." },
                                    search = new { type = "string", description = "Optional case-insensitive substring filter on company or role title." },
                                    limit = new { type = "integer", description = "Maximum items to return (1-100, default 25)." }
                                }
                            }
                        },
                        new
                        {
                            name = "get_application",
                            description = "Get full read-only details for a single job application owned by the authenticated user.",
                            annotations = new { readOnlyHint = true, destructiveHint = false },
                            inputSchema = new
                            {
                                type = "object",
                                required = new[] { "id" },
                                properties = new
                                {
                                    id = new { type = "integer", description = "Numeric application ID." }
                                }
                            }
                        },
                        new
                        {
                            name = "get_profile",
                            description = "Get the authenticated user's Search Profile criteria (target roles, pay floor, remote preference, must-haves, deal-breakers, standing answers). Requires profile:read scope.",
                            annotations = new { readOnlyHint = true, destructiveHint = false },
                            inputSchema = new
                            {
                                type = "object",
                                properties = new { }
                            }
                        },
                        new
                        {
                            name = "get_interview_packet",
                            description = "Generate the fact-locked Markdown Interview Prep Packet for a single application (posting, resume, STAR stories, rounds, gap bridges). Read-only.",
                            annotations = new { readOnlyHint = true, destructiveHint = false },
                            inputSchema = new
                            {
                                type = "object",
                                required = new[] { "id" },
                                properties = new
                                {
                                    id = new { type = "integer", description = "Numeric application ID." },
                                    roundId = new { type = "integer", description = "Optional interview round ID to focus the packet on." }
                                }
                            }
                        },
                        new
                        {
                            name = "list_stories",
                            description = "List the authenticated user's reusable STAR Story Bank items (optional tag/keyword filter). Read-only.",
                            annotations = new { readOnlyHint = true, destructiveHint = false },
                            inputSchema = new
                            {
                                type = "object",
                                properties = new
                                {
                                    search = new { type = "string", description = "Optional case-insensitive filter on title, tags, or STAR text." }
                                }
                            }
                        },
                        new
                        {
                            name = "get_analytics",
                            description = "Get deterministic pipeline conversion funnel, 6-week application velocity, fit performance, and factual insights. Read-only.",
                            annotations = new { readOnlyHint = true, destructiveHint = false },
                            inputSchema = new
                            {
                                type = "object",
                                properties = new { }
                            }
                        }
                    }
                }));

            case "tools/call":
                return await HandleToolCallAsync(id, body, token!);

            default:
                return Ok(RpcError(id, -32601, $"Method '{method}' not found."));
        }
    }

    private async Task<IActionResult> HandleToolCallAsync(object? id, JsonElement body, ApiToken token)
    {
        var userId = token.UserId;
        if (!body.TryGetProperty("params", out var paramsEl) || paramsEl.ValueKind != JsonValueKind.Object)
        {
            return Ok(RpcError(id, -32602, "Missing params object."));
        }

        var toolName = paramsEl.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String
            ? nameEl.GetString()
            : null;
        var hasArgs = paramsEl.TryGetProperty("arguments", out var argsEl) && argsEl.ValueKind == JsonValueKind.Object;

        switch (toolName)
        {
            case "list_applications":
            {
                string? statusFilter = null;
                string? search = null;
                int limit = 25;

                if (hasArgs)
                {
                    if (argsEl.TryGetProperty("status", out var stEl) && stEl.ValueKind == JsonValueKind.String)
                        statusFilter = stEl.GetString();
                    if (argsEl.TryGetProperty("search", out var srEl) && srEl.ValueKind == JsonValueKind.String)
                        search = srEl.GetString();
                    if (argsEl.TryGetProperty("limit", out var lmEl) && lmEl.TryGetInt32(out var parsedLimit))
                        limit = Math.Clamp(parsedLimit, 1, 100);
                }

                var query = _context.JobApplications
                    .AsNoTracking()
                    .Where(a => a.UserId == userId);

                if (!string.IsNullOrWhiteSpace(statusFilter))
                {
                    if (!Enum.TryParse<ApplicationStatus>(statusFilter, ignoreCase: true, out var parsedStatus))
                    {
                        return Ok(RpcResult(id, ToolError($"Unknown status '{statusFilter}'.")));
                    }
                    query = query.Where(a => a.Status == parsedStatus);
                }

                var apps = await query
                    .OrderByDescending(a => a.UpdatedUtc)
                    .ToListAsync();

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var needle = search.Trim();
                    apps = apps.Where(a =>
                        a.Company.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                        a.RoleTitle.Contains(needle, StringComparison.OrdinalIgnoreCase)).ToList();
                }

                var slice = apps.Take(limit).Select(a => new
                {
                    id = a.Id,
                    company = a.Company,
                    roleTitle = a.RoleTitle,
                    status = a.Status.ToString(),
                    fitVerdict = a.FitVerdict?.ToString(),
                    location = a.Location,
                    dateApplied = a.DateApplied?.ToString("yyyy-MM-dd"),
                    nextAction = a.NextAction,
                    nextActionDue = a.NextActionDue?.ToString("yyyy-MM-dd"),
                    updatedAt = a.UpdatedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
                }).ToList();

                var payload = JsonSerializer.Serialize(new { count = slice.Count, totalMatching = apps.Count, items = slice }, JsonOpts);
                return Ok(RpcResult(id, ToolOk(payload)));
            }

            case "get_application":
            {
                if (!hasArgs || !argsEl.TryGetProperty("id", out var appIdEl) || !appIdEl.TryGetInt32(out var appId) || appId <= 0)
                {
                    return Ok(RpcResult(id, ToolError("Required integer argument 'id' is missing or invalid.")));
                }

                var app = await _context.JobApplications
                    .AsNoTracking()
                    .Include(a => a.InterviewRounds)
                    .FirstOrDefaultAsync(a => a.Id == appId && a.UserId == userId);

                if (app is null)
                {
                    return Ok(RpcResult(id, ToolError($"Application {appId} not found.")));
                }

                var detail = new
                {
                    id = app.Id,
                    company = app.Company,
                    roleTitle = app.RoleTitle,
                    status = app.Status.ToString(),
                    fitVerdict = app.FitVerdict?.ToString(),
                    fitReasons = app.FitReasons,
                    location = app.Location,
                    url = app.PostingUrl ?? app.Url,
                    payMin = app.PayMin ?? app.SalaryMin,
                    payMax = app.PayMax ?? app.SalaryMax,
                    dateApplied = app.DateApplied?.ToString("yyyy-MM-dd"),
                    nextAction = app.NextAction,
                    nextActionDue = app.NextActionDue?.ToString("yyyy-MM-dd"),
                    notes = app.Notes,
                    elevatorPitch = app.ElevatorPitch,
                    companyResearch = app.CompanyResearch,
                    gapBridgesNotes = app.GapBridgesNotes,
                    noLiveAiPolicy = app.NoLiveAiPolicy,
                    postingText = app.PostingText,
                    interviewRounds = app.InterviewRounds
                        .OrderBy(r => r.RoundNumber)
                        .Select(r => new
                        {
                            id = r.Id,
                            roundNumber = r.RoundNumber,
                            roundType = r.RoundType,
                            scheduledLocal = r.ScheduledLocal?.ToString("yyyy-MM-ddTHH:mm"),
                            timeZoneLabel = r.TimeZoneLabel,
                            completed = r.Completed
                        })
                        .ToList()
                };

                var payload = JsonSerializer.Serialize(detail, JsonOpts);
                return Ok(RpcResult(id, ToolOk(payload)));
            }

            case "get_profile":
            {
                if (!token.HasScope("profile:read"))
                {
                    return Ok(RpcResult(id, ToolError("Token lacks required scope 'profile:read'.")));
                }

                var profile = await _context.SearchProfiles
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.UserId == userId);

                if (profile is null)
                {
                    var emptyPayload = JsonSerializer.Serialize(new { exists = false }, JsonOpts);
                    return Ok(RpcResult(id, ToolOk(emptyPayload)));
                }

                var profilePayload = JsonSerializer.Serialize(new
                {
                    exists = true,
                    targetRoles = profile.TargetRoles,
                    payFloor = profile.PayFloor,
                    remotePreference = profile.RemotePreference,
                    mustHaves = profile.MustHaves,
                    dealBreakers = profile.DealBreakers,
                    skipCompanies = profile.SkipCompanies,
                    standingAnswers = profile.StandingAnswers,
                    updatedAt = profile.UpdatedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
                }, JsonOpts);
                return Ok(RpcResult(id, ToolOk(profilePayload)));
            }

            case "get_interview_packet":
            {
                if (!hasArgs || !argsEl.TryGetProperty("id", out var appIdEl) || !appIdEl.TryGetInt32(out var appId) || appId <= 0)
                {
                    return Ok(RpcResult(id, ToolError("Required integer argument 'id' is missing or invalid.")));
                }

                int? roundId = null;
                if (argsEl.TryGetProperty("roundId", out var rIdEl) && rIdEl.TryGetInt32(out var parsedRoundId) && parsedRoundId > 0)
                {
                    roundId = parsedRoundId;
                }

                var app = await _context.JobApplications
                    .AsNoTracking()
                    .Include(a => a.ResumeVersion)
                    .Include(a => a.InterviewRounds)
                    .FirstOrDefaultAsync(a => a.Id == appId && a.UserId == userId);

                if (app is null)
                {
                    return Ok(RpcResult(id, ToolError($"Application {appId} not found.")));
                }

                var profile = await _context.SearchProfiles
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.UserId == userId);
                var resume = app.ResumeVersion ?? await _context.ResumeVersions
                    .AsNoTracking()
                    .Where(r => r.UserId == userId)
                    .OrderByDescending(r => r.CreatedUtc)
                    .FirstOrDefaultAsync();
                var rounds = app.InterviewRounds
                    .OrderBy(r => r.RoundNumber)
                    .ThenBy(r => r.ScheduledLocal)
                    .ToList();
                var focus = InterviewPacketService.ResolveFocusRound(rounds, roundId);
                var stories = await _context.StoryBankItems
                    .AsNoTracking()
                    .Where(s => s.UserId == userId)
                    .OrderByDescending(s => s.UpdatedUtc)
                    .ToListAsync();

                var packet = await _interviewPacket.BuildPacketAsync(app, profile, resume, rounds, focus, stories);
                var markdown = _interviewPacket.BuildMarkdown(packet);
                return Ok(RpcResult(id, ToolOk(markdown)));
            }

            case "list_stories":
            {
                string? search = null;
                if (hasArgs && argsEl.TryGetProperty("search", out var srEl) && srEl.ValueKind == JsonValueKind.String)
                {
                    search = srEl.GetString();
                }

                var stories = await _context.StoryBankItems
                    .AsNoTracking()
                    .Where(s => s.UserId == userId)
                    .OrderByDescending(s => s.UpdatedUtc)
                    .ToListAsync();

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var needle = search.Trim();
                    stories = stories.Where(s =>
                        s.Title.Contains(needle, StringComparison.OrdinalIgnoreCase)
                        || (s.Tags?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                        || (s.Action?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                        || (s.Result?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
                }

                var items = stories.Select(s => new
                {
                    id = s.Id,
                    title = s.Title,
                    tags = s.Tags,
                    situation = s.Situation,
                    task = s.Task,
                    action = s.Action,
                    result = s.Result
                }).ToList();

                var payload = JsonSerializer.Serialize(new { count = items.Count, items }, JsonOpts);
                return Ok(RpcResult(id, ToolOk(payload)));
            }

            case "get_analytics":
            {
                var apps = await _context.JobApplications
                    .AsNoTracking()
                    .Where(a => a.UserId == userId)
                    .Select(a => new JobApplication
                    {
                        Id = a.Id,
                        Status = a.Status,
                        DateSaved = a.DateSaved,
                        DateApplied = a.DateApplied,
                        FitVerdict = a.FitVerdict
                    })
                    .ToListAsync();

                var snapshot = PipelineAnalyticsService.Compute(apps, DateOnly.FromDateTime(DateTime.UtcNow));
                var payload = JsonSerializer.Serialize(snapshot, JsonOpts);
                return Ok(RpcResult(id, ToolOk(payload)));
            }

            default:
                return Ok(RpcError(id, -32601, $"Unknown tool '{toolName}'."));
        }
    }

    private async Task<(ApiToken? Token, IActionResult? Error)> AuthorizeReadTokenAsync()
    {
        var authHeader = Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return (null, StatusCode(401, new { error = "unauthorized", message = "Missing Authorization: Bearer <token> header." }));
        }

        var rawToken = authHeader["Bearer ".Length..].Trim();
        if (!rawToken.StartsWith(ApiToken.Prefix, StringComparison.Ordinal) || rawToken.Length < 20)
        {
            return (null, StatusCode(401, new { error = "unauthorized", message = "Invalid API token." }));
        }

        var hash = ApiToken.ComputeSha256Hex(rawToken);
        var token = await _context.ApiTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (token is null || token.IsRevoked)
        {
            return (null, StatusCode(401, new { error = "unauthorized", message = "Invalid or revoked API token." }));
        }

        if (!token.HasScope("applications:read"))
        {
            _logger.LogInformation("MCP bridge token {TokenId} denied missing scope applications:read", token.Id);
            return (null, StatusCode(403, new { error = "forbidden", message = "Token lacks required scope 'applications:read'." }));
        }

        token.LastUsedUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return (token, null);
    }

    private static object? ExtractId(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Number when el.TryGetInt64(out var n) => n,
        JsonValueKind.String => el.GetString(),
        _ => null
    };

    private static object RpcResult(object? id, object result) => new { jsonrpc = "2.0", id, result };

    private static object RpcError(object? id, int code, string message) =>
        new { jsonrpc = "2.0", id, error = new { code, message } };

    private static object ToolOk(string text) => new
    {
        content = new[] { new { type = "text", text } },
        isError = false
    };

    private static object ToolError(string message) => new
    {
        content = new[] { new { type = "text", text = message } },
        isError = true
    };
}
