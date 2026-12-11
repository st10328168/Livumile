using Livumile.Data;
using Livumile.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Livumile.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminServicesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminServicesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Display all services, including inactive ones.
        public async Task<IActionResult> Index()
        {
            var services = await _context.Services
                .OrderBy(s => s.Name)
                .ToListAsync();

            return View(services);
        }

        // Add service - display form.
        [HttpGet]
        public IActionResult Create()
        {
            return View(new Service());
        }

        // Add service - save.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Service service)
        {
            if (!ValidateService(service))
                return View(service);

            service.Id = 0;
            service.Name = service.Name.Trim();
            service.Description = service.Description.Trim();

            _context.Services.Add(service);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Service added successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Edit service - display form.
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var service = await _context.Services.FindAsync(id);

            if (service == null)
                return NotFound();

            return View(service);
        }

        // Edit service - save changes.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Service model)
        {
            if (id != model.Id)
                return BadRequest();

            if (!ValidateService(model))
                return View(model);

            var service = await _context.Services.FindAsync(id);

            if (service == null)
                return NotFound();

            service.Name = model.Name.Trim();
            service.Description = model.Description.Trim();
            service.Price = model.Price;
            service.DurationMinutes = model.DurationMinutes;
            service.IsActive = model.IsActive;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Service updated successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Activate or deactivate a service.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var service = await _context.Services.FindAsync(id);

            if (service == null)
                return NotFound();

            service.IsActive = !service.IsActive;

            await _context.SaveChangesAsync();

            TempData["Success"] = service.IsActive
                ? "Service activated successfully."
                : "Service deactivated successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Validate service information.
        private bool ValidateService(Service service)
        {
            if (string.IsNullOrWhiteSpace(service.Name))
            {
                ModelState.AddModelError(
                    nameof(service.Name),
                    "Please enter a service name.");
            }
            else if (service.Name.Trim().Length > 150)
            {
                ModelState.AddModelError(
                    nameof(service.Name),
                    "Service name cannot exceed 150 characters.");
            }

            if (string.IsNullOrWhiteSpace(service.Description))
            {
                ModelState.AddModelError(
                    nameof(service.Description),
                    "Please enter a service description.");
            }
            else if (service.Description.Trim().Length > 2000)
            {
                ModelState.AddModelError(
                    nameof(service.Description),
                    "Description cannot exceed 2,000 characters.");
            }

            if (service.Price <= 0 || service.Price > 1000000)
            {
                ModelState.AddModelError(
                    nameof(service.Price),
                    "Price must be greater than zero and cannot exceed R1,000,000.");
            }

            if (service.DurationMinutes <= 0 ||
                service.DurationMinutes > 1440)
            {
                ModelState.AddModelError(
                    nameof(service.DurationMinutes),
                    "Duration must be between 1 and 1,440 minutes.");
            }

            return ModelState.IsValid;
        }
    }
}
