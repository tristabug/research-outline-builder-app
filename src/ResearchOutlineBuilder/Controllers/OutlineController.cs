using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Controllers
{
    // My Outlines (home page), Create / Edit Outline, Outline View, and Delete Outline.
    public class OutlineController : Controller
    {
        private readonly ResearchOutlineContext context;

        public OutlineController(ResearchOutlineContext ctx) => context = ctx;

        // the signed-in user; every query below only sees their records (OwnedBy)
        private string? UserId => User.GetUserId();

        public IActionResult Index()
        {
            var outlines = context.Outlines.OwnedBy(UserId)
                .Include(o => o.Sections)
                .AsNoTracking()
                .OrderByDescending(o => o.DateModified)
                .ToList();
            return View(outlines);
        }

        // Outline View: the outline with its sections in order and each section's
        // resources in the order they were added, loaded in one query
        public IActionResult Details(int id)
        {
            var outline = context.Outlines.OwnedBy(UserId)
                .Include(o => o.Sections.OrderBy(s => s.Position))
                    .ThenInclude(s => s.SectionResources.OrderBy(sr => sr.DateAdded))
                    .ThenInclude(sr => sr.Resource)
                .AsNoTracking()
                .FirstOrDefault(o => o.OutlineId == id);

            if (outline == null) return NotFound();
            return View(outline);
        }

        [HttpGet]
        public IActionResult Create()
        {
            ViewBag.Action = "Create";
            return View("Edit", new Outline());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Outline outline)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Action = "Create";
                return View("Edit", outline);
            }

            var newOutline = new Outline
            {
                Title = outline.Title,
                Description = outline.Description,
                DateCreated = DateTime.Now,
                DateModified = DateTime.Now,
                // the signed-in user owns it
                UserId = User.GetUserId()
            };
            context.Outlines.Add(newOutline);
            context.SaveChanges();

            TempData["message"] = $"Created \"{newOutline.Title}\".";
            return RedirectToAction("Details", new { id = newOutline.OutlineId });
        }

        [HttpGet]
        public IActionResult Edit(int id)
        {
            var outline = context.Outlines.OwnedBy(UserId).FirstOrDefault(o => o.OutlineId == id);
            if (outline == null) return NotFound();

            ViewBag.Action = "Edit";
            return View(outline);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(Outline outline)
        {
            var existing = context.Outlines.OwnedBy(UserId).FirstOrDefault(o => o.OutlineId == outline.OutlineId);
            if (existing == null) return NotFound();

            if (!ModelState.IsValid)
            {
                ViewBag.Action = "Edit";
                return View(outline);
            }

            // copy only the editable fields so the dates can't be posted in
            existing.Title = outline.Title;
            existing.Description = outline.Description;
            existing.DateModified = DateTime.Now;
            context.SaveChanges();

            TempData["message"] = $"Saved \"{existing.Title}\".";
            return RedirectToAction("Details", new { id = existing.OutlineId });
        }

        [HttpGet]
        public IActionResult Delete(int id)
        {
            var outline = context.Outlines.OwnedBy(UserId)
                .Include(o => o.Sections)
                    .ThenInclude(s => s.SectionResources)
                .AsNoTracking()
                .FirstOrDefault(o => o.OutlineId == id);

            if (outline == null) return NotFound();
            return View(outline);
        }

        // deleting an outline deletes its sections and their resource links
        // (cascade delete); the resources themselves stay in the Resource Library
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(Outline outline)
        {
            var existing = context.Outlines.OwnedBy(UserId).FirstOrDefault(o => o.OutlineId == outline.OutlineId);
            if (existing == null) return NotFound();

            // The change log keeps its record of this outline, with the outline's ID cleared (its
            // title was copied in). The database can't clear it on its own here (see
            // ConfigureResourceChangeUsages), so it's cleared in the same save as the delete.
            // Usage rows for the outline's sections are cleared by the database.
            foreach (var usage in context.ResourceChangeUsages.Where(u => u.OutlineId == existing.OutlineId))
            {
                usage.OutlineId = null;
            }

            context.Outlines.Remove(existing);
            context.SaveChanges();

            TempData["message"] = $"Deleted \"{existing.Title}\".";
            return RedirectToAction("Index");
        }
    }
}
