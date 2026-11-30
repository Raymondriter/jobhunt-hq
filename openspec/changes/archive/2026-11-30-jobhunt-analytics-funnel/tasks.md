# Tasks

- [x] 1. Add `Services/PipelineAnalyticsService.cs` computing conversion funnel stages, 6-week velocity, fit-verdict response rates, and factual insights.
- [x] 2. Wire `PipelineAnalyticsSnapshot` into `DashboardViewModel`, `HomeController.Dashboard`, and `Views/Home/Dashboard.cshtml`.
- [x] 3. Expose `GET /api/v1/analytics` in `ApiV1Controller` and add it to `/api/v1/openapi.json`.
- [x] 4. Add unit and `WebApplicationFactory` integration tests in `JobHuntHQ.Tests`, then validate with `openspec validate --all --strict` and `dotnet test`.
