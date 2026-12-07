using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Controllers
{
    // Editing and removing the link between a resource and a section.
    // Removing a link never removes the resource from the Resource Library.
    public class SectionResourceController : Controller
    {
        private readonly ResearchOutlineContext context;

        public SectionResourceController(ResearchOutlineContext ctx) => context = ctx;

        // the signed-in user; every query below only sees their records (OwnedBy)
        private string? UserId => User.GetUserId();

        // Add Resource to Section. resourceId pre-selects a resource, e.g. one
        // just created with "Create New Resource".
        [HttpGet]
        public IActionResult Add(int sectionId, ResourceType? type, string? search, int? resourceId)
        {
            var model = BuildAddModel(sectionId, type, search);
            if (model == null) return NotFound();

            if (resourceId.HasValue && model.Resources.Any(r => r.ResourceId == resourceId))
                model.ResourceId = resourceId;
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Add(int sectionId, AddResourceViewModel input)
        {
            var section = context.Sections.OwnedBy(UserId)
                .Include(s => s.Outline)
                .FirstOrDefault(s => s.SectionId == sectionId);
            if (section == null) return NotFound();

            // check the rules again on the server, since the list may be out of date
            Resource? resource = null;
            if (input.ResourceId == null)
            {
                ModelState.AddModelError(nameof(input.ResourceId), "Please choose a resource.");
            }
            else
            {
                // only your own resources: someone else's is treated as not existing
                resource = context.Resources.OwnedBy(UserId).FirstOrDefault(r => r.ResourceId == input.ResourceId.Value);
                if (resource == null)
                    ModelState.AddModelError(nameof(input.ResourceId), "That resource no longer exists.");
                else if (resource.IsArchived)
                    ModelState.AddModelError(nameof(input.ResourceId),
                        $"\"{resource.Title}\" is archived. Restore it in the Resource Library before adding it to a section.");
                else if (context.SectionResources.Any(sr => sr.SectionId == sectionId && sr.ResourceId == resource.ResourceId))
                    ModelState.AddModelError(nameof(input.ResourceId),
                        $"\"{resource.Title}\" is already in {section.Name}.");
            }

            if (!ModelState.IsValid || resource == null)
            {
                var model = BuildAddModel(sectionId, input.Type, input.Search)!;
                model.ResourceId = model.Resources.Any(r => r.ResourceId == input.ResourceId) ? input.ResourceId : null;
                model.Notes = input.Notes;
                return View(model);
            }

            context.SectionResources.Add(new SectionResource
            {
                SectionId = sectionId,
                ResourceId = resource.ResourceId,
                Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
                DateAdded = DateTime.Now
            });
            section.Outline.DateModified = DateTime.Now;
            context.SaveChanges();

            TempData["message"] = $"Added \"{resource.Title}\" to {section.Name}.";
            return RedirectToAction("Details", "Outline",
                new { id = section.OutlineId }, $"section-{section.SectionId}");
        }

        [HttpGet]
        public IActionResult EditNotes(int id)
        {
            var link = GetLink(id);
            if (link == null) return NotFound();
            return View(link);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditNotes(SectionResource sectionResource)
        {
            var link = GetLink(sectionResource.SectionResourceId);
            if (link == null) return NotFound();

            link.Notes = string.IsNullOrWhiteSpace(sectionResource.Notes)
                ? null : sectionResource.Notes.Trim();
            link.Section.Outline.DateModified = DateTime.Now;
            context.SaveChanges();

            TempData["message"] = $"Saved notes for \"{link.Resource.Title}\".";
            return RedirectToOutline(link);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Remove(int id)
        {
            var link = GetLink(id);
            if (link == null) return NotFound();

            context.SectionResources.Remove(link);
            link.Section.Outline.DateModified = DateTime.Now;
            context.SaveChanges();

            TempData["message"] = $"Removed \"{link.Resource.Title}\" from {link.Section.Name}. " +
                "It's still in the Resource Library.";
            return RedirectToOutline(link);
        }

        // the section plus the resources that can be added to it: active (not archived),
        // not already in this section, narrowed by the type filter and title search
        private AddResourceViewModel? BuildAddModel(int sectionId, ResourceType? type, string? search)
        {
            var section = context.Sections.OwnedBy(UserId)
                .Include(s => s.Outline)
                .AsNoTracking()
                .FirstOrDefault(s => s.SectionId == sectionId);
            if (section == null) return null;

            search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
            var query = context.Resources.OwnedBy(UserId).AsNoTracking()
                .Where(r => !r.IsArchived)
                .Where(r => !r.SectionResources.Any(sr => sr.SectionId == sectionId));
            if (type.HasValue)
                query = query.Where(r => r.ResourceType == type.Value);
            if (search != null)
                query = query.Where(r => r.Title.Contains(search));

            return new AddResourceViewModel
            {
                Section = section,
                Type = type,
                Search = search,
                Resources = query.OrderBy(r => r.Title).ToList()
            };
        }

        private SectionResource? GetLink(int id) =>
            context.SectionResources.OwnedBy(UserId)
                .Include(sr => sr.Resource)
                .Include(sr => sr.Section)
                    .ThenInclude(s => s.Outline)
                .FirstOrDefault(sr => sr.SectionResourceId == id);

        private IActionResult RedirectToOutline(SectionResource link) =>
            RedirectToAction("Details", "Outline",
                new { id = link.Section.OutlineId }, $"section-{link.SectionId}");
    }
}
