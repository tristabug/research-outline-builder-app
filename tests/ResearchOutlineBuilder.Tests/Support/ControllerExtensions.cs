using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Tests.Support;

public static class ControllerExtensions
{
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

    private static T WithUser<T>(this T controller, ClaimsPrincipal user) where T : Controller
    {
        var httpContext = new DefaultHttpContext { User = user };
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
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
