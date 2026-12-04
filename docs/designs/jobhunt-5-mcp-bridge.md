# JOBHUNT-5 — Bring-Your-Own-AI MCP Bridge (Design & Prototype)

**Status:** Minimal read-only prototype (feature-flagged OFF by default)  
**Target Endpoint:** `POST /mcp` (Streamable HTTP JSON-RPC 2.0)  
**Feature Flag:** `FeatureFlags:McpBridgeEnabled` (`false` by default in `appsettings.json`)

---

## 1. Goal & Hard Boundary

JobMise is the **workbench, not the worker**. Users bring their own AI assistant (Claude Desktop, Claude Code, Cursor, Codex, Antigravity, Muse) to prepare applications and manage their search. Today, AI clients connect via REST (`/api/v1`) or `/llms.txt`.

The **MCP Bridge** exposes JobMise directly as a **Model Context Protocol (MCP)** server over Streamable HTTP (`POST /mcp`) so MCP-capable clients can discover and invoke tools natively — **with zero extra hosting cost (\$0/mo on Azure F1 Free)** and **zero submission capabilities**.

### Non-Negotiable Invariants
1. **Read-only prototype:** Exposes only `list_applications` and `get_application`. No write, delete, or submit tools.
2. **Never-submit boundary:** JobMise never submits applications, never logs into job boards, and never hosts LLM inference.
3. **Existing API v1 token passthrough:** Reuses `Authorization: Bearer jhq_...` personal API tokens (SHA-256 hashed in `ApiTokens`, immediately revocable on `/Profile`).
4. **Strict tenant isolation:** Every query filters by `UserId == token.UserId` and enforces the `applications:read` scope (`401` on invalid/revoked token, `403` on missing scope).
5. **Feature-flagged OFF by default:** When `FeatureFlags:McpBridgeEnabled` is `false` (default), `POST /mcp` returns `404 Not Found` with zero exposed surface.

---

## 2. Protocol & Tool Surface

Implements JSON-RPC 2.0 over HTTP (`POST /mcp`, `Content-Type: application/json`):

| JSON-RPC Method | Behavior |
|---|---|
| `initialize` | Returns `protocolVersion: "2024-11-05"`, `capabilities: { tools: {} }`, and `serverInfo: { name: "jobmise-mcp", version: "0.1.0" }`. |
| `notifications/initialized` | Returns `202 Accepted`. |
| `ping` | Returns empty result `{}`. |
| `tools/list` | Lists the two read-only tools with JSON Schema input definitions and `readOnlyHint: true`. |
| `tools/call` | Invokes `list_applications` or `get_application` scoped to the authenticated token's `UserId`. Unknown tools return JSON-RPC `-32601` / tool error. |

### Tool Definitions
1. **`list_applications`** (`readOnlyHint: true`)
   - Optional arguments: `status` (e.g. `Saved`, `Applied`, `Interview`), `search` (substring match on company or role title), `limit` (`1..100`, default `25`).
   - Returns JSON text content with `{ count, items: [{ id, company, roleTitle, status, fitVerdict, location, dateApplied, nextAction, nextActionDue, updatedAt }] }`.
2. **`get_application`** (`readOnlyHint: true`)
   - Required argument: `id` (integer application ID).
   - Returns JSON text content with full read-only application details (including `postingText`, `elevatorPitch`, `companyResearch`, `gapBridgesNotes`, `noLiveAiPolicy`, `notes`, and `interviewRounds`).
   - Returns `{ isError: true }` when the ID does not exist or belongs to another user (never leaks cross-tenant existence).

---

## 3. Enabling & Client Configuration (When Opted In)

To enable in Azure App Service (or locally):
```text
FeatureFlags__McpBridgeEnabled=true
```

Example MCP client configuration (once enabled):
```json
{
  "mcpServers": {
    "jobmise": {
      "url": "https://jobmise.com/mcp",
      "headers": {
        "Authorization": "Bearer jhq_<your_applications_read_token>"
      }
    }
  }
}
```

---

## 4. Future Expansion (Out of Scope for Prototype)
- Read-only `get_profile`, `get_application_packet`, and `get_interview_packet` tools (gated by `profile:read` / `packets:generate` scopes).
- Opt-in `fit_check` and `sync_outcome` tools (preserving the never-submit and never-downgrade invariants).
- Per-token rate limiting shared with `ApiV1Controller`.
