
using Livumile.Data;
using Livumile.Models;
using Livumile.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Livumile.Controllers
{
    [Authorize]
    public class PaymentController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly PayFastService _payFastService;

        public PaymentController(
            ApplicationDbContext context,
            PayFastService payFastService)
        {
            _context = context;
            _payFastService = payFastService;
        }

        [HttpGet]
        public async Task<IActionResult> Checkout(int id)
        {
            var customerId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            var appointment = await _context.Appointments
                .Include(a => a.Service)
                .FirstOrDefaultAsync(a =>
                    a.Id == id &&
                    a.CustomerId == customerId);

            if (appointment == null)
                return NotFound();

            var payment = await _context.Payments
                .FirstOrDefaultAsync(p =>
                    p.AppointmentId == appointment.Id);

            if (payment == null)
                return NotFound();

            if (payment.PaymentStatus == "Paid")
                return RedirectToAction(
                    "Confirmation",
                    "Booking",
                    new { id = appointment.Id });

            if (appointment.Service == null)
                return NotFound();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var paymentData = _payFastService.CreatePaymentData(
                payment.PaymentReference,
                payment.Amount,
                $"Livumile - {appointment.Service.Name}",
                $"{baseUrl}/Payment/Success",
                $"{baseUrl}/Payment/Cancel",
                $"{baseUrl}/Payment/ITN"
            );

            ViewBag.ProcessUrl = _payFastService.ProcessUrl;

            return View("Checkout", paymentData);
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Success()
        {
            return View();
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Cancel()
        {
            return View();
        }
    }
}
