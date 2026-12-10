using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;    // QueryHelpers
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Controllers
{
    // Resource Library, Create Resource (choose type, then enter fields), Edit Resource,
    // Archive and Restore. Resources are never deleted, so there is no Delete action.
    //
    // Every action that changes a resource records it in the change log (ChangeLog), saved in
    // the same SaveChanges. A new action that changes a resource must do the same, and join the
    // list in ChangeLogGuardTests.
    public class ResourceController : Controller
    {
        private readonly ResearchOutlineContext context;
        private readonly ChangeLog changeLog;

        // fields that are set by the app, never by a posted form
        private static readonly HashSet<string> NotEditable = new()
        {
            nameof(Resource.ResourceId),
            nameof(Resource.ResourceType),
            nameof(Resource.IsArchived),
            nameof(Resource.DateCreated),
            nameof(Resource.DateArchived),
            nameof(Resource.UserId),
            nameof(Resource.User),
            nameof(Resource.SectionResources),
            nameof(Resource.Changes)
        };

        public ResourceController(ResearchOutlineContext ctx)
        {
            context = ctx;
            changeLog = new ChangeLog(ctx);
        }

        // the signed-in user; every query below only sees their records (OwnedBy)
        private string? UserId => User.GetUserId();

        public IActionResult Index(string? status, ResourceType? type, string? search)
        {
            bool showArchived = status == "archived";
            search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

            var query = context.Resources.OwnedBy(UserId).AsNoTracking()
                .Where(r => r.IsArchived == showArchived);
            if (type.HasValue)
                query = query.Where(r => r.ResourceType == type.Value);
            if (search != null)
                query = query.Where(r => r.Title.Contains(search));

            var model = new ResourceLibraryViewModel
            {
                ShowArchived = showArchived,
                Type = type,
                Search = search,
                Items = query
                    .OrderBy(r => r.Title)
                    .Select(r => new ResourceListItem { Resource = r, SectionCount = r.SectionResources.Count })
                    .ToList(),
                ActiveCount = context.Resources.OwnedBy(UserId).Count(r => !r.IsArchived),
                ArchivedCount = context.Resources.OwnedBy(UserId).Count(r => r.IsArchived)
            };
            return View(model);
        }

        // Resource Details at /resources/{id}: the resource, the sections that use it, and its
        // change log. Only your own resource; anyone else's is Not Found.
        public IActionResult Details(int id)
        {
            var resource = context.Resources.OwnedBy(UserId)
                .Include(r => r.SectionResources)
                    .ThenInclude(sr => sr.Section)
                    .ThenInclude(s => s.Outline)
                .AsNoTracking()
                .FirstOrDefault(r => r.ResourceId == id);
            if (resource == null) return NotFound();

            // read through the change log's own owner rule, not only the resource's
            var changes = context.ResourceChanges.OwnedBy(UserId)
                .Where(c => c.ResourceId == id)
                .Include(c => c.Fields)
                .Include(c => c.Usages)
                .AsSplitQuery()
                .AsNoTracking()
                .ToList();

            return View(ResourceDetailsViewModel.From(resource, changes));
        }

        // step 1 (no type yet): choose the type; step 2: the form for that type
        [HttpGet]
        public IActionResult Create(ResourceType? type, string? returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            if (type == null) return View("ChooseType");

            ViewBag.Action = "Create";
            return View("Edit", NewResource(type.Value));
        }

        [HttpPost]
        [ActionName("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePost(ResourceType type, string? returnUrl)
        {
            var resource = NewResource(type);
            if (!await TryUpdateResourceAsync(resource))
            {
                ViewBag.Action = "Create";
                ViewBag.ReturnUrl = returnUrl;
                return View("Edit", resource);
            }

            resource.DateCreated = DateTime.Now;
            // the signed-in user owns it
            resource.UserId = User.GetUserId();
            context.Resources.Add(resource);
            changeLog.Created(resource);
            context.SaveChanges();

            TempData["message"] = $"Created {resource.TypeName.ToLower()} \"{resource.Title}\".";

            // going back to another page (e.g. Add Resource to Section): pass the new
            // resource's id along so that page can select it
            if (Url.IsLocalUrl(returnUrl))
                return Redirect(QueryHelpers.AddQueryString(returnUrl, "resourceId", resource.ResourceId.ToString()));
            return RedirectToAction("Index");
        }

        [HttpGet]
        public IActionResult Edit(int id, string? returnUrl)
        {
            var resource = context.Resources.OwnedBy(UserId).FirstOrDefault(r => r.ResourceId == id);
            if (resource == null) return NotFound();

            ViewBag.Action = "Edit";
            ViewBag.ReturnUrl = returnUrl;
            return View(resource);
        }

        // editing updates the resource everywhere it's used, since sections link to it
        [HttpPost]
        [ActionName("Edit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditPost(int id, string? returnUrl)
        {
            var resource = context.Resources.OwnedBy(UserId).FirstOrDefault(r => r.ResourceId == id);
            if (resource == null) return NotFound();

            if (!await TryUpdateResourceAsync(resource))
            {
                ViewBag.Action = "Edit";
                ViewBag.ReturnUrl = returnUrl;
                return View("Edit", resource);
            }

            // only the fields that changed; an edit that changes nothing adds no change
            changeLog.Edited(resource);
            context.SaveChanges();

            TempData["message"] = $"Saved \"{resource.Title}\".";
            return RedirectBack(returnUrl);
        }

        [HttpGet]
        public IActionResult Archive(int id)
        {
            var resource = context.Resources.OwnedBy(UserId)
                .Include(r => r.SectionResources)
                    .ThenInclude(sr => sr.Section)
                    .ThenInclude(s => s.Outline)
                .AsNoTracking()
                .FirstOrDefault(r => r.ResourceId == id);
            if (resource == null) return NotFound();
            if (resource.IsArchived) return RedirectToAction("Index", new { status = "archived" });

            return View(resource);
        }

        // archived resources stay in every section that already uses them,
        // but can't be added to new sections until restored
        [HttpPost]
        [ActionName("Archive")]
        [ValidateAntiForgeryToken]
        public IActionResult ArchivePost(int id)
        {
            var resource = context.Resources.OwnedBy(UserId).FirstOrDefault(r => r.ResourceId == id);
            if (resource == null) return NotFound();

            if (!resource.IsArchived)
            {
                resource.IsArchived = true;
                resource.DateArchived = DateTime.Now;
                changeLog.Archived(resource);
                context.SaveChanges();
                TempData["message"] = $"Archived \"{resource.Title}\".";
            }
            return RedirectToAction("Index");
        }

        // restoring needs no confirmation page since it doesn't remove anything. Goes back to the
        // Archived tab, or to returnUrl (Resource Details sends its own address).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Restore(int id, string? returnUrl = null)
        {
            var resource = context.Resources.OwnedBy(UserId).FirstOrDefault(r => r.ResourceId == id);
            if (resource == null) return NotFound();

            if (resource.IsArchived)
            {
                resource.IsArchived = false;
                resource.DateArchived = null;
                changeLog.Restored(resource);
                context.SaveChanges();
                TempData["message"] = $"Restored \"{resource.Title}\".";
            }
            if (Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return RedirectToAction("Index", new { status = "archived" });
        }

        private static Resource NewResource(ResourceType type) => type switch
        {
            ResourceType.JournalArticle => new JournalArticle(),
            ResourceType.NewsArticle => new NewsArticle(),
            ResourceType.Media => new Media(),
            _ => new Placeholder()
        };

        // binds the posted form onto the resource's actual type (Journal Article, etc.)
        // and validates it, skipping the fields the app sets itself
        private async Task<bool> TryUpdateResourceAsync(Resource resource)
        {
            var valueProvider = await CompositeValueProvider.CreateAsync(ControllerContext);
            return await TryUpdateModelAsync(resource, resource.GetType(), string.Empty, valueProvider,
                metadata => metadata.PropertyName == null || !NotEditable.Contains(metadata.PropertyName));
        }

        // after saving, go back to wherever the user came from (only local URLs)
        private IActionResult RedirectBack(string? returnUrl) =>
            Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index");
    }
}
