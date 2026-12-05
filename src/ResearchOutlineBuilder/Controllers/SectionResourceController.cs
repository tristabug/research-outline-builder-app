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

        private SectionResource? GetLink(int id) =>
            context.SectionResources
                .Include(sr => sr.Resource)
                .Include(sr => sr.Section)
                    .ThenInclude(s => s.Outline)
                .FirstOrDefault(sr => sr.SectionResourceId == id);

        private IActionResult RedirectToOutline(SectionResource link) =>
            RedirectToAction("Details", "Outline",
                new { id = link.Section.OutlineId }, $"section-{link.SectionId}");
    }
}
