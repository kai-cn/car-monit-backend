# CarMonit API Host

Initial ASP.NET Core host only. It exposes /health/live and /health/ready, applies a safe X-Trace-Id correlation middleware, and registers the provider-neutral ADO.NET connection factory. No production API routes are migrated yet.

Runtime connection configuration:
- Database__ProviderInvariantName
- ConnectionStrings__Primary

The readiness endpoint fails closed if the provider is not registered or connectivity is unavailable. No secrets are stored in appsettings.json.
