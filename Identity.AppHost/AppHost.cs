// Local development entry point: starts the API and the Vite+ dev server. The SQLite connection
// string stays in Identity.App/appsettings.Development.json, it isn't a secret.
var builder = DistributedApplication.CreateBuilder(args);

// The "https" launch profile keeps https://localhost:7038 (and http://localhost:5256): it is the
// OIDC issuer/redirect origin and the baseUrl written into the generated identity-api-client.ts.
// The endpoints aren't proxied, so the API itself listens on those ports. Aspire runs projects
// from their own directory, which the relative paths in appsettings (database, certificates,
// client generation) rely on.
var api = builder.AddDotnetProject("identity", "../Identity.App/Identity.App.csproj",
        options => options.LaunchProfileName = "https")
    .WithEndpoint("https", endpoint => endpoint.IsProxied = false)
    .WithEndpoint("http", endpoint => endpoint.IsProxied = false)
    .WithUrlForEndpoint("https", url => url.DisplayText = "App")
    .WithUrl("https://localhost:7038/swagger", "Swagger");

const string clientPath = "../Identity.Client";

// The API proxies everything outside /api to this server (StaticFileConfig), so it keeps the
// fixed port 5173 from Vite instead of a port chosen by Aspire. Run `npm install` there once:
// the app host doesn't install packages.
builder.AddViteApp("client", clientPath, "dev")
    .WithNpm(install: false)
    .WithHttpEndpoint(port: 5173, isProxied: false)
    .WithParentRelationship(api);

builder.Build().Run();
