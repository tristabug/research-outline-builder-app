using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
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
// Accounts are stored in the same database, through ResearchOutlineContext.
builder.Services
    .AddDefaultIdentity<ApplicationUser>(options =>
    {
        // there's no email sender, so accounts can't be confirmed by email
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;

        // at least 8 characters, with an uppercase letter, a lowercase letter, and a number
        options.Password.RequiredLength = 8;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireDigit = true;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddEntityFrameworkStores<ResearchOutlineContext>();
builder.Services.AddRazorPages();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

// Identity's built-in UI includes pages this app can't support: anything that sends email
// (there's no email sender), external logins, two-factor sign-in, and personal-data downloads.
// They return Not Found, and the Log in, Register, and account pages don't link to them.
string[] unsupportedIdentityPages =
[
    "ForgotPassword", "ForgotPasswordConfirmation", "ResetPassword", "ResetPasswordConfirmation",
    "ResendEmailConfirmation", "ConfirmEmail", "ConfirmEmailChange", "RegisterConfirmation",
    "ExternalLogin", "LoginWith2fa", "LoginWithRecoveryCode",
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

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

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

// My Outlines is the home page
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Outline}/{action=Index}/{id?}")
    .WithStaticAssets();

// Identity's Register, Log in, Log out, and account pages, under /identity/account/
app.MapRazorPages()
    .WithStaticAssets();

app.Run();
