# api-v1-and-muse-sync Specification

## Purpose
Expose a scoped, personal Bearer-token REST API (`/api/v1`) and OpenAPI 3.0.3 schema (`/api/v1/openapi.json`) so external bring-your-own-AI workflows such as Muse can read criteria, upload resumes, fetch packets, and sync application outcomes idempotently with JobHunt HQ as the single source of truth.

## Requirements

### Requirement: Scoped SHA-256 Personal API Tokens
The system SHALL issue `jhq_`-prefixed personal API tokens shown once at creation, store only their lowercase SHA-256 hex digest, enforce least-privilege capability scopes (`profile:read`, `profile:write`, `applications:read`, `applications:write`, `postings:write`, `fitcheck:run`, `packets:generate`, `calendar:read`), and support instant self-serve revocation.

#### Scenario: Missing, invalid, or under-scoped token
- **WHEN** a request to `/api/v1/*` omits the Bearer token or presents a revoked token
- **THEN** the API returns `401 Unauthorized`; when a valid token lacks the required scope, it returns `403 Forbidden`.

### Requirement: Idempotent External Agent Outcome Sync
The system SHALL provide `POST /api/v1/sync/outcome`, `POST /api/v1/sync/batch`, and `POST /api/v1/sync/workspace` keyed by `attemptId` (or `Company + RoleTitle`) so replaying payloads adds zero duplicates, `"interrupted"` attempts remain `Saved` with `blockingQuestion`, and `"confirmed"` attempts never downgrade applications already in `Screening`, `Interview`, or `Offer`.

#### Scenario: Replaying an outcome batch
- **WHEN** an external agent posts the same `/api/v1/sync/batch` payload twice
- **THEN** the second pass reports `createdCount = 0` and preserves total tracked counts and active interview stages.

### Requirement: Resume Upload and Portability Endpoints
The system SHALL support idempotent multipart PDF uploads on `POST /api/v1/resumes` (enforcing PDF-only, 10 MB/file, and 50 MB/user quota) and full account JSON export on `GET /api/v1/export`, and SHALL NEVER expose any submit endpoint.

#### Scenario: Rejecting non-PDF uploads
- **WHEN** a client posts a non-PDF file to `POST /api/v1/resumes`
- **THEN** the API returns `400 Bad Request`.
