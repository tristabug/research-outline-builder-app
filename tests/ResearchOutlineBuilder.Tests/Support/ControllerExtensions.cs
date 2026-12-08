using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Tests.Support;

public static class ControllerExtensions
{
    // MVC's own services (model binding, validation, URL helpers), so actions that bind a
    // posted form or check a return URL work the way they do in the app
    private static readonly IServiceProvider MvcServices = new ServiceCollection()
        .AddLogging()
        .AddControllersWithViews().Services
        .BuildServiceProvider();

    // Makes a controller act as if this user sent the request, the way the app sees a
    // signed-in user: their account ID and email as claims.
    public static T SignedInAs<T>(this T controller, ApplicationUser user) where T : Controller =>
        controller.WithUser(new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, user.UserName!),
                new Claim(ClaimTypes.Email, user.Email!),
            ],
            authenticationType: "Test")));

    // Gives the request a posted form, for actions that read it (for example creating a resource).
    public static T WithForm<T>(this T controller, Dictionary<string, string> fields) where T : Controller
    {
        var request = controller.HttpContext.Request;
        request.Method = "POST";
        request.ContentType = "application/x-www-form-urlencoded";
        request.Form = new FormCollection(fields.ToDictionary(f => f.Key, f => new StringValues(f.Value)));
        return controller;
    }

    private static T WithUser<T>(this T controller, ClaimsPrincipal user) where T : Controller
    {
        var httpContext = new DefaultHttpContext { User = user, RequestServices = MvcServices };
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext,
            RouteData = new RouteData(),
            ActionDescriptor = new ControllerActionDescriptor(),
            ValueProviderFactories = [new FormValueProviderFactory(), new QueryStringValueProviderFactory()],
        };
        // actions set TempData["message"]; keep it in memory for the test
        controller.TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider());
        return controller;
    }

    private sealed class InMemoryTempDataProvider : ITempDataProvider
    {
        private IDictionary<string, object> values = new Dictionary<string, object>();
        public IDictionary<string, object> LoadTempData(HttpContext context) => values;
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) => this.values = values;
    }
}
