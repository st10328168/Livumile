using Livumile.Data;
using Livumile.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Livumile.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminAppointmentsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminAppointmentsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Display all appointments, or appointments for a selected closed date.
        [HttpGet]
        public async Task<IActionResult> Index(DateOnly? closedDate = null)
        {
            var appointmentsQuery = _context.Appointments
                .Include(a => a.Customer)
                .Include(a => a.Service)
                .AsQueryable();

            if (closedDate.HasValue)
            {
                var filterTimeZone = TimeZoneInfo.FindSystemTimeZoneById(
                    OperatingSystem.IsWindows()
                        ? "South Africa Standard Time"
                        : "Africa/Johannesburg");

                var localStart = DateTime.SpecifyKind(
                    closedDate.Value.ToDateTime(TimeOnly.MinValue),
                    DateTimeKind.Unspecified);

                var localEnd = localStart.AddDays(1);

                var utcStart = TimeZoneInfo.ConvertTimeToUtc(
                    localStart, filterTimeZone);

                var utcEnd = TimeZoneInfo.ConvertTimeToUtc(
                    localEnd, filterTimeZone);

                appointmentsQuery = appointmentsQuery.Where(a =>
                    a.AppointmentDate >= utcStart &&
                    a.AppointmentDate < utcEnd &&
                    a.Status != "Cancelled");
            }

            var appointments = await appointmentsQuery
                .OrderByDescending(a => a.AppointmentDate)
                .ToListAsync();

            var appointmentIds = appointments
                .Select(a => a.Id)
                .ToList();

            var customerIds = appointments
                .Select(a => a.CustomerId)
                .Distinct()
                .ToList();

            var customerNames = await _context.UserClaims
                .Where(c => customerIds.Contains(c.UserId)
                         && c.ClaimType == "FullName")
                .ToDictionaryAsync(
                    c => c.UserId,
                    c => c.ClaimValue ?? "");

            var payments = await _context.Payments
                .Where(p => appointmentIds.Contains(p.AppointmentId))
                .ToDictionaryAsync(p => p.AppointmentId);

            var closedDates = await _context.DateClosures
                .Select(d => d.ClosedDate)
                .ToListAsync();

            var timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows()
                    ? "South Africa Standard Time"
                    : "Africa/Johannesburg");

            var model = appointments.Select(a =>
            {
                payments.TryGetValue(a.Id, out var payment);

                customerNames.TryGetValue(
                    a.CustomerId, out var customerName);

                var localAppointmentDate = TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.SpecifyKind(
                        a.AppointmentDate,
                        DateTimeKind.Utc),
                    timeZone);

                var appointmentDateOnly =
                    DateOnly.FromDateTime(localAppointmentDate);

                return new AdminAppointmentViewModel
                {
                    Id = a.Id,

                    CustomerName = string.IsNullOrWhiteSpace(customerName)
                        ? a.Customer?.UserName ?? "Unknown customer"
                        : customerName,

                    CustomerEmail = a.Customer?.Email ?? "No email",

                    ServiceName = a.Service?.Name ?? "Unknown service",

                    AppointmentDate = a.AppointmentDate,

                    DurationMinutes = a.Service?.DurationMinutes ?? 0,

                    AppointmentType = a.AppointmentType,

                    AppointmentStatus = a.Status,

                    PaymentAmount = payment?.Amount ?? 0,

                    PaymentStatus = payment?.PaymentStatus ?? "Not found",

                    PaymentReference = payment?.PaymentReference ?? "",

                    IsDateClosed = closedDates.Contains(appointmentDateOnly)
                };
            }).ToList();

            ViewBag.ClosedDateFilter = closedDate;

            return View(model);
        }

        // Update appointment status.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(
    int id,
    string status,
    DateOnly? closedDate = null)
        {
            if (status != "Confirmed" && status != "Cancelled")
            {
                return BadRequest("Invalid appointment status.");
            }

            var appointment = await _context.Appointments.FindAsync(id);

            if (appointment == null)
            {
                return NotFound();
            }

            // A cancelled appointment cannot be reopened.
            if (appointment.Status == "Cancelled")
            {
                TempData["Error"] =
                    "This appointment has already been cancelled.";

                return RedirectToAction(nameof(Index), new { closedDate });
            }

            // Only fully paid appointments can be confirmed.
            if (status == "Confirmed")
            {
                var payment = await _context.Payments
                    .FirstOrDefaultAsync(p => p.AppointmentId == id);

                if (payment == null ||
                    !string.Equals(
                        payment.PaymentStatus,
                        "Paid",
                        StringComparison.OrdinalIgnoreCase))
                {
                    TempData["Error"] =
                        "This appointment cannot be confirmed because full payment has not been received.";

                    return RedirectToAction(nameof(Index), new { closedDate });
                }
            }

            appointment.Status = status;

            await _context.SaveChangesAsync();

            TempData["Success"] = status == "Confirmed"
                ? "Appointment confirmed successfully."
                : "Appointment cancelled successfully.";

            return RedirectToAction(nameof(Index), new { closedDate });
        }
    }
}
