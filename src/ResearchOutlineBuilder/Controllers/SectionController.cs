using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Controllers
{
    // Add / Edit Section, Delete Section, and moving sections up or down.
    public class SectionController : Controller
    {
        private readonly ResearchOutlineContext context;

        public SectionController(ResearchOutlineContext ctx) => context = ctx;

        // the signed-in user; every query below only sees their records (OwnedBy)
        private string? UserId => User.GetUserId();

        [HttpGet]
        public IActionResult Add(int outlineId)
        {
            var outline = context.Outlines.OwnedBy(UserId).FirstOrDefault(o => o.OutlineId == outlineId);
            if (outline == null) return NotFound();

            ViewBag.Action = "Add";
            ViewBag.OutlineTitle = outline.Title;
            return View("Edit", new Section { OutlineId = outlineId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Add(Section section)
        {
            var outline = context.Outlines.OwnedBy(UserId).FirstOrDefault(o => o.OutlineId == section.OutlineId);
            if (outline == null) return NotFound();

            if (!ModelState.IsValid)
            {
                ViewBag.Action = "Add";
                ViewBag.OutlineTitle = outline.Title;
                return View("Edit", section);
            }

            // new sections go at the bottom of the outline
            int lastPosition = context.Sections
                .Where(s => s.OutlineId == section.OutlineId)
                .Max(s => (int?)s.Position) ?? 0;

            var newSection = new Section
            {
                OutlineId = section.OutlineId,
                Name = section.Name.Trim(),
                Notes = section.Notes,
                Position = lastPosition + 1
            };
            context.Sections.Add(newSection);
            outline.DateModified = DateTime.Now;
            context.SaveChanges();

            TempData["message"] = $"Added section \"{newSection.Name}\".";
            return RedirectToOutline(newSection);
        }

        [HttpGet]
        public IActionResult Edit(int id)
        {
            var section = context.Sections.OwnedBy(UserId)
                .Include(s => s.Outline)
                .FirstOrDefault(s => s.SectionId == id);
            if (section == null) return NotFound();

            ViewBag.Action = "Edit";
            ViewBag.OutlineTitle = section.Outline.Title;
            return View(section);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(Section section)
        {
            var existing = context.Sections.OwnedBy(UserId)
                .Include(s => s.Outline)
                .FirstOrDefault(s => s.SectionId == section.SectionId);
            if (existing == null) return NotFound();

            if (!ModelState.IsValid)
            {
                ViewBag.Action = "Edit";
                ViewBag.OutlineTitle = existing.Outline.Title;
                section.OutlineId = existing.OutlineId;
                return View(section);
            }

            // copy only the editable fields; the outline and position stay the same
            existing.Name = section.Name.Trim();
            existing.Notes = section.Notes;
            existing.Outline.DateModified = DateTime.Now;
            context.SaveChanges();

            TempData["message"] = $"Saved section \"{existing.Name}\".";
            return RedirectToOutline(existing);
        }

        [HttpGet]
        public IActionResult Delete(int id)
        {
            var section = context.Sections.OwnedBy(UserId)
                .Include(s => s.Outline)
                .Include(s => s.SectionResources)
                .AsNoTracking()
                .FirstOrDefault(s => s.SectionId == id);
            if (section == null) return NotFound();

            return View(section);
        }

        // deleting a section deletes its resource links (cascade delete);
        // the resources themselves stay in the Resource Library
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(Section section)
        {
            var existing = context.Sections.OwnedBy(UserId)
                .Include(s => s.Outline)
                    .ThenInclude(o => o.Sections)
                .FirstOrDefault(s => s.SectionId == section.SectionId);
            if (existing == null) return NotFound();

            var outline = existing.Outline;
            context.Sections.Remove(existing);

            // renumber the remaining sections so positions stay 1, 2, 3...
            int position = 1;
            foreach (var s in outline.Sections
                .Where(s => s.SectionId != existing.SectionId)
                .OrderBy(s => s.Position))
            {
                s.Position = position++;
            }

            outline.DateModified = DateTime.Now;
            context.SaveChanges();

            TempData["message"] = $"Deleted section \"{existing.Name}\".";
            return RedirectToAction("Details", "Outline", new { id = outline.OutlineId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MoveUp(int id) => Move(id, up: true);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MoveDown(int id) => Move(id, up: false);

        // swap a section's position with the section just above or below it
        private IActionResult Move(int id, bool up)
        {
            var section = context.Sections.OwnedBy(UserId)
                .Include(s => s.Outline)
                .FirstOrDefault(s => s.SectionId == id);
            if (section == null) return NotFound();

            var siblings = context.Sections.Where(s => s.OutlineId == section.OutlineId);
            var neighbor = up
                ? siblings.Where(s => s.Position < section.Position)
                          .OrderByDescending(s => s.Position).FirstOrDefault()
                : siblings.Where(s => s.Position > section.Position)
                          .OrderBy(s => s.Position).FirstOrDefault();

            // already at the top or bottom: nothing to do
            if (neighbor != null)
            {
                (section.Position, neighbor.Position) = (neighbor.Position, section.Position);
                section.Outline.DateModified = DateTime.Now;
                context.SaveChanges();
            }

            return RedirectToOutline(section);
        }

        // back to the Outline View, scrolled to the section
        private IActionResult RedirectToOutline(Section section) =>
            RedirectToAction("Details", "Outline",
                new { id = section.OutlineId }, $"section-{section.SectionId}");
    }
}
