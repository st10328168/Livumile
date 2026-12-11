using Livumile.Data;
using Livumile.Models;
using Livumile.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Livumile.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminDateClosuresController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminDateClosuresController(ApplicationDbContext context)
        {
            _context = context;
        }

        private static TimeZoneInfo GetSouthAfricaTimeZone()
        {
            return TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows()
                    ? "South Africa Standard Time"
                    : "Africa/Johannesburg");
        }

        private async Task LoadClosuresAsync()
        {
            var closures = await _context.DateClosures
                .OrderBy(d => d.ClosedDate)
                .ToListAsync();

            var appointmentCounts = new Dictionary<int, int>();

            var timeZone = GetSouthAfricaTimeZone();

            foreach (var closure in closures)
            {
                var localDayStart = DateTime.SpecifyKind(
                    closure.ClosedDate.ToDateTime(TimeOnly.MinValue),
                    DateTimeKind.Unspecified);

                var localNextDayStart = localDayStart.AddDays(1);

                var utcDayStart = TimeZoneInfo.ConvertTimeToUtc(
                    localDayStart,
                    timeZone);

                var utcNextDayStart = TimeZoneInfo.ConvertTimeToUtc(
                    localNextDayStart,
                    timeZone);

                var count = await _context.Appointments
                    .CountAsync(a =>
                        a.AppointmentDate >= utcDayStart &&
                        a.AppointmentDate < utcNextDayStart &&
                        a.Status != "Cancelled");

                appointmentCounts[closure.Id] = count;
            }

            ViewBag.Closures = closures;
            ViewBag.ClosureAppointmentCounts = appointmentCounts;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            await LoadClosuresAsync();

            return View(new DateClosureViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CloseDate(
            DateClosureViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await LoadClosuresAsync();

                return View("Index", model);
            }

            var closedDate = model.ClosedDate!.Value;

            var southAfricaTimeZone = GetSouthAfricaTimeZone();

            var today = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    southAfricaTimeZone));

            if (closedDate < today)
            {
                TempData["Error"] = "You cannot close a date in the past.";
                return RedirectToAction(nameof(Index));
            }

            var alreadyClosed = await _context.DateClosures
                .AnyAsync(d => d.ClosedDate == closedDate);

            if (alreadyClosed)
            {
                TempData["Error"] = "This date is already closed.";
                return RedirectToAction(nameof(Index));
            }

            if (closedDate.DayOfWeek == DayOfWeek.Monday)
            {
                TempData["Error"] = "Monday is already a non-working day.";
                return RedirectToAction(nameof(Index));
            }

            var closure = new DateClosure
            {
                ClosedDate = closedDate,
                Reason = model.Reason?.Trim() ?? string.Empty,
                CreatedAt = DateTime.UtcNow
            };

            _context.DateClosures.Add(closure);
            await _context.SaveChangesAsync();

            TempData["Success"] = "The date has been closed successfully. Existing appointments have not been cancelled.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReopenDate(int id)
        {
            var closure = await _context.DateClosures
                .FirstOrDefaultAsync(d => d.Id == id);

            if (closure == null)
            {
                return NotFound();
            }

            _context.DateClosures.Remove(closure);
            await _context.SaveChangesAsync();

            TempData["Success"] = "The date has been reopened successfully.";

            return RedirectToAction(nameof(Index));
        }
    }
}
