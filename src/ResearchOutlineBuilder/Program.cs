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


app.Run();
