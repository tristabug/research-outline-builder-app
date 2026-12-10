using Microsoft.AspNetCore.Diagnostics;  // ExceptionHandledType
using Microsoft.AspNetCore.Diagnostics.HealthChecks;  // HealthCheckOptions
using Microsoft.AspNetCore.Identity;    // SecurityStampValidatorOptions
using Microsoft.AspNetCore.Mvc.Authorization;
using Azure.Monitor.OpenTelemetry.AspNetCore;  // UseAzureMonitor
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Every page needs a signed-in user. Signed-out visitors are sent to Log in, then back to the
// page they asked for. Pages marked [AllowAnonymous] are open to everyone: Identity's Log in,
// Register, and Log out pages, the Privacy page (HomeController), and the error page (ErrorController).
// (A filter, rather than an authorization fallback policy, so static files like CSS stay
// public and the Log in page is styled.)
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AuthorizeFilter()));
builder.Services.AddRouting(options => options.LowercaseUrls = true);

// SQL Server connection string comes from appsettings.json, overridden locally by appsettings.Development.json.
// Queries and saves are retried when SQL Server reports a transient failure, such as error 40613 while a
// serverless Azure SQL database resumes from auto-pause. Waits between tries grow (0s, 1s, 3s, 7s, 15s, then
// 30s each), so 8 retries wait about 2 minutes in all, enough to cover a resume of about a minute. Errors that
// aren't transient (like a bad query) fail at once, and a database that's already running never needs a retry.
// The retry strategy can't replay a transaction started with BeginTransaction; wrap any future one in
// context.Database.CreateExecutionStrategy().Execute(...).
builder.Services.AddDbContext<ResearchOutlineContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("ResearchOutlineContext"),
        sqlOptions => sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 8,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorNumbersToAdd: null)));

// Accounts (ASP.NET Core Identity) with its built-in Register, Log in, and Log out pages.
// Accounts are stored in the same database, through ResearchOutlineContext. The password and
// email rules are in Models/AccountRules.cs, shared with the tests.
builder.Services
    .AddDefaultIdentity<ApplicationUser>(AccountRules.Apply)
    .AddEntityFrameworkStores<ResearchOutlineContext>();
builder.Services.AddRazorPages();

// gives outlines and resources with no owner to the first account (see OwnerlessDataClaim)
builder.Services.AddSingleton<OwnerlessDataClaim.Status>();
builder.Services.AddScoped<OwnerlessDataClaim>();

// deletes an account and everything it owns (the Delete account page)
builder.Services.AddScoped<AccountDeletion>();

// Check a sign-in cookie's account on every request, not every 30 minutes (Identity's default),
// so a deleted account, or one whose password was changed elsewhere, is signed out everywhere
// at once instead of seeing an empty app until then. It's one small lookup per request.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

// ...except while drawing the error page for a crash. That check reads the database, and the
// crash may be the database not answering, so checking again would crash the error page too.
// The error page only uses the sign-in to choose its links; it reads no data.
builder.Services.ConfigureApplicationCookie(options =>
{
    var validate = options.Events.OnValidatePrincipal;
    options.Events.OnValidatePrincipal = context =>
        ErrorPages.IsDrawingCrashPage(context.HttpContext) ? Task.CompletedTask : validate(context);
});

// /health and /health/ready (see Models/HealthEndpoints.cs). Only the database check is
// registered: /health runs no checks, and /health/ready runs the ones tagged "ready".
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: [HealthEndpoints.ReadyTag]);

// Application Insights (Azure Monitor), only where APPLICATIONINSIGHTS_CONNECTION_STRING is set,
// which is the hosted app's App Service setting. Locally and in the tests it's off. It records each
// request (the address with query values removed, the result, and how long it took), errors, and
// log entries at Warning and above (Logging:OpenTelemetry in appsettings.json). It doesn't record
// SQL, form fields, or the visitor's IP address. What it keeps is on the Privacy page.
if (!string.IsNullOrEmpty(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
{
    builder.Services.AddOpenTelemetry().UseAzureMonitor();
}

var app = builder.Build();

// Configure the HTTP request pipeline.
// Error pages are handled here, once, for the whole app (see ErrorController and Models/ErrorPages.cs):
// - A crash shows the error page as a 500, or a 503 when the database didn't answer even after the
//   retries. In Development, the detailed exception page shows instead.
// - Any error response without a page of its own (a controller's NotFound(), an unknown address, a
//   turned-off Identity page, an expired form) is drawn by the same error page, keeping its status code
//   and the address the browser asked for. Controllers just return NotFound() and the like.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(new ExceptionHandlerOptions
    {
        ExceptionHandlingPath = "/error/500",
        // a fresh set of services for the error page, so nothing from the failed request (like a
        // database context in a bad state) is reused
        CreateScopeForErrors = true,
        // ErrorController logs the crash with the reference the page shows, so it isn't logged twice.
        // If drawing the error page fails too, this still logs the original crash.
        SuppressDiagnosticsCallback = context => context.ExceptionHandledBy == ExceptionHandledType.ExceptionHandlingPath,
    });
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/error/{0}");

app.UseHttpsRedirection();
app.UseRouting();

// Identity's built-in UI includes pages this app can't support: anything that sends email
// (there's no email sender), external logins, two-factor sign-in, and personal-data downloads,
// plus its separate Lockout page (the Log in page shows the lockout message itself).
// They return Not Found (the error page), and the Log in, Register, and account pages don't link to them.
string[] unsupportedIdentityPages =
[
    "ForgotPassword", "ForgotPasswordConfirmation", "ResetPassword", "ResetPasswordConfirmation",
    "ResendEmailConfirmation", "ConfirmEmail", "ConfirmEmailChange", "RegisterConfirmation",
    "ExternalLogin", "LoginWith2fa", "LoginWithRecoveryCode", "Lockout",
    "Manage/Email", "Manage/ExternalLogins", "Manage/SetPassword",
    "Manage/TwoFactorAuthentication", "Manage/EnableAuthenticator", "Manage/ResetAuthenticator",
    "Manage/GenerateRecoveryCodes", "Manage/ShowRecoveryCodes", "Manage/Disable2fa",
    "Manage/PersonalData", "Manage/DownloadPersonalData", "Manage/DeletePersonalData",
];
app.Use(async (context, next) =>
{
    // StartsWithSegments ignores case and matches whole segments, so "ForgotPassword"
    // doesn't also match "ForgotPasswordConfirmation"
    if (unsupportedIdentityPages.Any(page =>
            context.Request.Path.StartsWithSegments($"/Identity/Account/{page}")))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});

// /health/ready wakes the database, so it's Not Found (the error page) unless the request
// sends the key (see Models/HealthEndpoints.cs). The key is read on each request, from the
// HealthChecks:ReadyKey setting (on App Service, the HealthChecks__ReadyKey app setting).
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments(HealthEndpoints.ReadyPath)
        && !HealthEndpoints.HasReadyKey(context, app.Configuration[HealthEndpoints.KeySetting]))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});

// Identity's pages refuse to redirect to another site after logging in (so a link can't send
// people elsewhere), but they refuse by throwing an error. Drop any ReturnUrl that isn't a
// page on this site first, so Log in just goes to My Outlines instead.
app.Use(async (context, next) =>
{
    var query = context.Request.Query;
    if (context.Request.Path.StartsWithSegments("/Identity")
        && query.TryGetValue("ReturnUrl", out var returnUrl)   // the key ignores case
        && !IsLocalUrl(returnUrl.ToString()))
    {
        context.Request.QueryString = QueryString.Create(query
            .Where(pair => !pair.Key.Equals("ReturnUrl", StringComparison.OrdinalIgnoreCase))
            .SelectMany(pair => pair.Value.Select(value => new KeyValuePair<string, string?>(pair.Key, value))));
    }
    await next();
});

app.UseAuthentication();

// on a signed-in request, if any outlines or resources have no owner and this is the first
// account, it takes them over (see Models/DataLayer/OwnerlessDataClaim.cs). Not while drawing the
// error page for a crash, which reads no data (the crash may be the database not answering).
app.Use(async (context, next) =>
{
    if (context.User.GetUserId() is string userId && !ErrorPages.IsDrawingCrashPage(context))
    {
        await context.RequestServices.GetRequiredService<OwnerlessDataClaim>()
            .ClaimIfFirstAccountAsync(userId);
    }
    await next();
});

app.UseAuthorization();

app.MapStaticAssets();

// open without signing in: the sign-in filter only applies to the app's pages (controllers)
app.MapHealthChecks(HealthEndpoints.Path, new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks(HealthEndpoints.ReadyPath,
    new HealthCheckOptions { Predicate = check => check.Tags.Contains(HealthEndpoints.ReadyTag) });

// Outline View at /outlines/{id}
app.MapControllerRoute(
    name: "outline",
    pattern: "outlines/{id:int}",
    defaults: new { controller = "Outline", action = "Details" })
    .WithStaticAssets();

// Add Resource to Section at /sections/{sectionId}/resources/add
app.MapControllerRoute(
    name: "add_resource",
    pattern: "sections/{sectionId:int}/resources/add",
    defaults: new { controller = "SectionResource", action = "Add" })
    .WithStaticAssets();

// Resource Library at /resources
app.MapControllerRoute(
    name: "resources",
    pattern: "resources",
    defaults: new { controller = "Resource", action = "Index" })
    .WithStaticAssets();

// Resource Details at /resources/{id}
app.MapControllerRoute(
    name: "resource",
    pattern: "resources/{id:int}",
    defaults: new { controller = "Resource", action = "Details" })
    .WithStaticAssets();

// My Outlines is the home page
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Outline}/{action=Index}/{id?}")
    .WithStaticAssets();

// Identity's Register, Log in, Log out, and account pages, under /identity/account/
app.MapRazorPages()
    .WithStaticAssets();

app.Run();

// The same rule ASP.NET Core uses for "local" URLs: a path on this site ("/resources" or
// "~/resources"), but not "//other.site" or "/\other.site" (or "~//" and "~/\"), which
// browsers treat as another site.
static bool IsLocalUrl(string url)
{
    if (string.IsNullOrEmpty(url)) return false;
    if (url[0] == '/') return url.Length == 1 || (url[1] != '/' && url[1] != '\\');
    if (url.Length > 1 && url[0] == '~' && url[1] == '/')
        return url.Length == 2 || (url[2] != '/' && url[2] != '\\');
    return false;
}

// lets the tests start the whole app (WebApplicationFactory<Program>)
public partial class Program { }
