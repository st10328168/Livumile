using Livumile.Data;
using Livumile.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Security.Claims;

namespace Livumile.Controllers
{
    [Authorize]
    public class BookingController : Controller
    {
        private readonly ApplicationDbContext _context;

        private static readonly TimeOnly[] ArrivalTimes =
        {
            new TimeOnly(9, 0),
            new TimeOnly(10, 30),
            new TimeOnly(12, 30),
            new TimeOnly(15, 0),
            new TimeOnly(16, 30)
        };

        public BookingController(ApplicationDbContext context)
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

        private void SetServiceDetails(Service service)
        {
            ViewBag.ServiceName = service.Name;
            ViewBag.ServicePrice = service.Price;
        }

        [HttpGet]
        public async Task<IActionResult> Create(int serviceId)
        {
            var service = await _context.Services
                .FirstOrDefaultAsync(s =>
                    s.Id == serviceId && s.IsActive);

            if (service == null)
            {
                return NotFound();
            }

            var southAfricaTimeZone = GetSouthAfricaTimeZone();

            var todayInSouthAfrica = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    southAfricaTimeZone));

            var earliestDate = todayInSouthAfrica.AddDays(1);

            if (earliestDate.DayOfWeek == DayOfWeek.Monday)
            {
                earliestDate = earliestDate.AddDays(1);
            }

            var model = new Livumile.ViewModels.BookAppointmentViewModel
            {
                ServiceId = service.Id,
                AppointmentDate = earliestDate
            };
            SetServiceDetails(service);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
    Livumile.ViewModels.BookAppointmentViewModel model)
        {
            var service = await _context.Services
                .FirstOrDefaultAsync(s =>
                    s.Id == model.ServiceId && s.IsActive);

            if (service == null)
            {
                return NotFound();
            }

            SetServiceDetails(service);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var southAfricaTimeZone = GetSouthAfricaTimeZone();

            var todayInSouthAfrica = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    southAfricaTimeZone));

            if (model.AppointmentDate!.Value <= todayInSouthAfrica)
            {
                ModelState.AddModelError(
                    nameof(model.AppointmentDate),
                    "Please select a date starting from tomorrow.");

                return View(model);
            }

            var customerId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(customerId))
            {
                return Challenge();
            }

            var selectedDate = model.AppointmentDate.Value;

            if (selectedDate.DayOfWeek == DayOfWeek.Monday)
            {
                ModelState.AddModelError(
                    nameof(model.AppointmentDate),
                    "Appointments are not available on Mondays. Please select Tuesday to Sunday.");

                return View(model);
            }

            var dateIsClosed = await _context.DateClosures
                .AnyAsync(d => d.ClosedDate == selectedDate);

            if (dateIsClosed)
            {
                ModelState.AddModelError(
                    nameof(model.AppointmentDate),
                    "Appointments are unavailable on this date due to unforeseen circumstances. Please select another date.");

                return View(model);
            }

            var localDayStart = DateTime.SpecifyKind(
                selectedDate.ToDateTime(TimeOnly.MinValue),
                DateTimeKind.Unspecified);

            var localNextDayStart = localDayStart.AddDays(1);

            var utcDayStart = TimeZoneInfo.ConvertTimeToUtc(
                localDayStart,
                southAfricaTimeZone);

            var utcNextDayStart = TimeZoneInfo.ConvertTimeToUtc(
                localNextDayStart,
                southAfricaTimeZone);

            var existingAppointments = await _context.Appointments
                .Where(a =>
                    a.AppointmentDate >= utcDayStart &&
                    a.AppointmentDate < utcNextDayStart &&
                    a.Status != "Cancelled")
                .Select(a => a.AppointmentDate)
                .ToListAsync();

            DateTime? assignedAppointmentDate = null;

            foreach (var arrivalTime in ArrivalTimes)
            {
                var localArrivalDateTime = DateTime.SpecifyKind(
                    selectedDate.ToDateTime(arrivalTime),
                    DateTimeKind.Unspecified);

                var utcArrivalDateTime =
                    TimeZoneInfo.ConvertTimeToUtc(
                        localArrivalDateTime,
                        southAfricaTimeZone);

                if (!existingAppointments.Contains(utcArrivalDateTime))
                {
                    assignedAppointmentDate = utcArrivalDateTime;
                    break;
                }
            }

            if (assignedAppointmentDate == null)
            {
                ModelState.AddModelError(
                    nameof(model.AppointmentDate),
                    "All five appointment slots are booked for this date. Please choose another date.");

                return View(model);
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var appointment = new Appointment
                {
                    CustomerId = customerId,
                    ServiceId = service.Id,
                    AppointmentDate = assignedAppointmentDate.Value,
                    AppointmentType = model.AppointmentType,
                    Status = "Pending",
                    CreatedAt = DateTime.UtcNow
                };

                _context.Appointments.Add(appointment);
                await _context.SaveChangesAsync();

                var payment = new Payment
                {
                    AppointmentId = appointment.Id,
                    Amount = service.Price,
                    PaymentReference = $"LIV-{Guid.NewGuid():N}",
                    PaymentStatus = "Pending",
                    PaymentMethod = "PayFast",
                    CreatedAt = DateTime.UtcNow
                };

                _context.Payments.Add(payment);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                return RedirectToAction(
                    "Confirmation",
                    new { id = appointment.Id });
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is PostgresException pgEx
                    && pgEx.SqlState == PostgresErrorCodes.UniqueViolation
                    && pgEx.ConstraintName == "IX_Appointments_AppointmentDate")
            {
                await transaction.RollbackAsync();

                ModelState.AddModelError(
                    nameof(model.AppointmentDate),
                    "That arrival slot was just booked by another customer. Please try booking another date.");

                return View(model);
            }
        }
        [HttpGet]
        [AllowAnonymous]
        
        public async Task<IActionResult> UnavailableDates()
        {
            var timeZone = GetSouthAfricaTimeZone();

            var today = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    timeZone));

            var endDate = today.AddDays(365);

            var unavailableDates = new HashSet<DateOnly>();

            // Mondays are always unavailable.
            for (var date = today; date <= endDate; date = date.AddDays(1))
            {
                if (date.DayOfWeek == DayOfWeek.Monday)
                {
                    unavailableDates.Add(date);
                }
            }

            // Retrieve manually closed dates.
            var closedDates = await _context.DateClosures
                .Where(d => d.ClosedDate >= today &&
                            d.ClosedDate <= endDate)
                .Select(d => d.ClosedDate)
                .ToListAsync();

            foreach (var date in closedDates)
            {
                unavailableDates.Add(date);
            }

            // Retrieve active appointments for the next 365 days.
            var localStart = DateTime.SpecifyKind(
                today.ToDateTime(TimeOnly.MinValue),
                DateTimeKind.Unspecified);

            var localEnd = DateTime.SpecifyKind(
                endDate.AddDays(1).ToDateTime(TimeOnly.MinValue),
                DateTimeKind.Unspecified);

            var utcStart = TimeZoneInfo.ConvertTimeToUtc(localStart, timeZone);
            var utcEnd = TimeZoneInfo.ConvertTimeToUtc(localEnd, timeZone);

            var appointments = await _context.Appointments
                .Where(a =>
                    a.AppointmentDate >= utcStart &&
                    a.AppointmentDate < utcEnd &&
                    a.Status != "Cancelled")
                .Select(a => a.AppointmentDate)
                .ToListAsync();

            var appointmentCounts = appointments
                .Select(a => DateOnly.FromDateTime(
                    TimeZoneInfo.ConvertTimeFromUtc(
                        DateTime.SpecifyKind(a, DateTimeKind.Utc),
                        timeZone)))
                .GroupBy(date => date)
                .ToDictionary(group => group.Key, group => group.Count());

            // A date with all five arrival slots occupied is unavailable.
            foreach (var entry in appointmentCounts)
            {
                if (entry.Value >= 5)
                {
                    unavailableDates.Add(entry.Key);
                }
            }

            return Json(unavailableDates
                .OrderBy(date => date)
                .Select(date => date.ToString("yyyy-MM-dd")));
        }
        [HttpGet]
        public async Task<IActionResult> MyAppointments()
        {
            var customerId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(customerId))
            {
                return Challenge();
            }

            var appointments = await _context.Appointments
                .Where(a => a.CustomerId == customerId)
                .Include(a => a.Service)
                .OrderByDescending(a => a.AppointmentDate)
                .ToListAsync();

            var appointmentIds = appointments
                .Select(a => a.Id)
                .ToList();

            var payments = await _context.Payments
                .Where(p => appointmentIds.Contains(p.AppointmentId))
                .ToDictionaryAsync(p => p.AppointmentId);

            ViewBag.Payments = payments;

            return View(appointments);
        }
        [HttpGet]
        public async Task<IActionResult> Confirmation(int id)
        {
            var customerId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            var appointment = await _context.Appointments
                .Include(a => a.Service)
                .Include(a => a.Customer)
                .FirstOrDefaultAsync(a =>
                    a.Id == id &&
                    a.CustomerId == customerId);

            if (appointment == null)
            {
                return NotFound();
            }

            var payment = await _context.Payments
                .FirstOrDefaultAsync(p =>
                    p.AppointmentId == appointment.Id);

            ViewBag.Payment = payment;

            return View(appointment);
        }
    }
}