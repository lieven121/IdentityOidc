// Local development entry point: starts the API and the Vite+ dev server and hands the API its
// development secrets. Set the values in this project's user secrets; Aspire asks for the missing
// ones in the dashboard. The SQLite connection string stays in
// Identity.App/appsettings.Development.json, it isn't a secret.
var builder = DistributedApplication.CreateBuilder(args);

// Secrets: user secrets "Parameters:backend-client-secret" / "Parameters:test-user-password".
// Passed to the API as the secret of the "backend-application" client and the password of the
// seeded Test user (OpenIddict:ApplicationConfigs:1 and OpenIddict:Users:0 in appsettings.Development.json).
var backendClientSecret = builder.AddParameter("backend-client-secret", secret: true);
var testUserPassword = builder.AddParameter("test-user-password", secret: true);

// The "https" launch profile keeps https://localhost:7038 (and http://localhost:5256): it is the
// OIDC issuer/redirect origin and the baseUrl written into the generated identity-api-client.ts.
// The endpoints aren't proxied, so the API itself listens on those ports. Aspire runs projects
// from their own directory, which the relative paths in appsettings (database, certificates,
// client generation) rely on.
var api = builder.AddDotnetProject("identity", "../Identity.App/Identity.App.csproj",
        options => options.LaunchProfileName = "https")
    .WithEndpoint("https", endpoint => endpoint.IsProxied = false)
    .WithEndpoint("http", endpoint => endpoint.IsProxied = false)
    .WithEnvironment("OpenIddict__ApplicationConfigs__1__ClientSecret", backendClientSecret)
    .WithEnvironment("OpenIddict__Users__0__Password", testUserPassword)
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
