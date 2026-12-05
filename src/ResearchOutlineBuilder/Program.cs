using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddRouting(options => options.LowercaseUrls = true);

// SQL Server connection string comes from appsettings.json, overridden locally by appsettings.Development.json
builder.Services.AddDbContext<ResearchOutlineContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("ResearchOutlineContext")));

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
