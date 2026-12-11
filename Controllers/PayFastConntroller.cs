using Npgsql;
using Livumile.Data;
using Livumile.Models;
using Livumile.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;

namespace Livumile.Controllers
{
    [Authorize]
    public class PayFastController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly PayFastService _payFast;
        private readonly PayFastSettings _settings;
        private readonly ILogger<PayFastController> _logger;

        public PayFastController(
            ApplicationDbContext context,
            PayFastService payFast,
            IOptions<PayFastSettings> options,
            ILogger<PayFastController> logger)
        {
            _context = context;
            _payFast = payFast;
            _settings = options.Value;
            _logger = logger;
        }

        // CUSTOMER CHECKOUT
        [HttpGet]
        public async Task<IActionResult> Checkout(int appointmentId)
        {
            var customerId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(customerId))
            {
                return Challenge();
            }

            var appointment = await _context.Appointments
                .Include(a => a.Service)
                .FirstOrDefaultAsync(a =>
                    a.Id == appointmentId &&
                    a.CustomerId == customerId);

            if (appointment == null)
            {
                return NotFound();
            }

            if (appointment.Status == "Cancelled")
            {
                return BadRequest(
                    "Payment cannot be made for a cancelled appointment.");
            }

            var payment = await _context.Payments
                .FirstOrDefaultAsync(p =>
                    p.AppointmentId == appointment.Id);

            if (payment == null)
            {
                return NotFound("Payment record not found.");
            }

            if (payment.PaymentStatus != "Pending")
            {
                return BadRequest(
                    "This payment is no longer awaiting payment.");
            }

            var returnUrl = Url.Action(
                nameof(Return),
                "PayFast",
                null,
                Request.Scheme)!;

            var cancelUrl = Url.Action(
                nameof(Cancel),
                "PayFast",
                null,
                Request.Scheme)!;

            var notifyUrl = Url.Action(
                nameof(Notify),
                "PayFast",
                null,
                Request.Scheme)!;

            _logger.LogInformation(
                "PayFast Notify URL: {NotifyUrl}",
                notifyUrl);

            var paymentData = _payFast.CreatePaymentData(
                payment.PaymentReference,
                payment.Amount,
                appointment.Service?.Name ??
                    "Livumile Consultation",
                returnUrl,
                cancelUrl,
                notifyUrl);

            ViewBag.ProcessUrl = _payFast.ProcessUrl;

            return View("RedirectToPayFast", paymentData);
        }

        // CUSTOMER RETURNS FROM PAYFAST
        [HttpGet]
        public async Task<IActionResult> Return(
            string? m_payment_id)
        {
            var payment = await _context.Payments
                .FirstOrDefaultAsync(p =>
                    p.PaymentReference == m_payment_id);

            if (payment == null)
            {
                return NotFound();
            }

            return RedirectToAction(
                "Confirmation",
                "Booking",
                new { id = payment.AppointmentId });
        }

        // CUSTOMER CANCELS PAYMENT
        [HttpGet]
        public async Task<IActionResult> Cancel(
            string? m_payment_id)
        {
            var payment = await _context.Payments
                .FirstOrDefaultAsync(p =>
                    p.PaymentReference == m_payment_id);

            if (payment == null)
            {
                return NotFound();
            }

            return RedirectToAction(
                "Confirmation",
                "Booking",
                new { id = payment.AppointmentId });
        }

        // PAYFAST INSTANT TRANSACTION NOTIFICATION
        [AllowAnonymous]
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Notify()
        {
            if (!Request.HasFormContentType)
            {
                return BadRequest(
                    "Invalid notification content type.");
            }

            var sourceIp = HttpContext.Connection.RemoteIpAddress;

            _logger.LogWarning(
                "PayFast ITN source IP received: {SourceIp}",
                sourceIp?.ToString() ?? "NULL");

            if (!IsPayFastSource(sourceIp))
            {
                _logger.LogWarning(
                    "Rejected PayFast notification from IP: {SourceIp}",
                    sourceIp?.ToString() ?? "NULL");

                return BadRequest(
                    "Unrecognised PayFast source IP.");
            }

            var form = await Request.ReadFormAsync();

            var isValid = await _payFast.ValidateITNAsync(form);

            if (!isValid)
            {
                return BadRequest(
                    "Invalid PayFast notification.");
            }

            if (!form.TryGetValue(
                    "merchant_id", out var merchantId) ||
                merchantId.ToString() != _settings.MerchantId)
            {
                return BadRequest("Merchant ID mismatch.");
            }

            if (!form.TryGetValue(
                    "payment_status", out var status) ||
                status.ToString() != "COMPLETE")
            {
                return Ok();
            }

            if (!form.TryGetValue(
                    "m_payment_id", out var reference) ||
                string.IsNullOrWhiteSpace(reference.ToString()))
            {
                return BadRequest(
                    "Payment reference missing.");
            }

            if (!form.TryGetValue(
                    "pf_payment_id", out var payFastId) ||
                string.IsNullOrWhiteSpace(payFastId.ToString()))
            {
                return BadRequest(
                    "PayFast transaction ID missing.");
            }

            if (!form.TryGetValue(
                    "amount_gross", out var grossAmount) ||
                !decimal.TryParse(
                    grossAmount.ToString(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var amountReceived))
            {
                return BadRequest(
                    "Invalid payment amount.");
            }

            var payment = await _context.Payments
                .FirstOrDefaultAsync(p =>
                    p.PaymentReference == reference.ToString());

            if (payment == null)
            {
                return NotFound(
                    "Payment record not found.");
            }

            // Prevent a PayFast transaction from being reused
            // for another Livumile payment.
            var transactionAlreadyUsed = await _context.Payments
                .AnyAsync(p =>
                    p.PayFastPaymentId == payFastId.ToString() &&
                    p.Id != payment.Id);

            if (transactionAlreadyUsed)
            {
                _logger.LogWarning(
                    "PayFast transaction {PayFastPaymentId} was already used.",
                    payFastId.ToString());

                return BadRequest(
                    "This PayFast transaction has already been processed.");
            }

            // Prevent processing an already-paid payment again.
            if (payment.PaymentStatus == "Paid")
            {
                return Ok();
            }

            // Confirm the amount received matches the booking amount.
            if (Math.Abs(
                    payment.Amount - amountReceived) > 0.01m)
            {
                return BadRequest(
                    "Payment amount mismatch.");
            }

            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a =>
                    a.Id == payment.AppointmentId);

            if (appointment == null)
            {
                return NotFound(
                    "Appointment not found.");
            }

            payment.PaymentStatus = "Paid";
            payment.PayFastPaymentId = payFastId.ToString();
            payment.PaidAt = DateTime.UtcNow;

            // Do not restore an appointment that was cancelled.
            if (appointment.Status != "Cancelled")
            {
                appointment.Status = "Confirmed";
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is PostgresException postgresException &&
                      postgresException.SqlState == PostgresErrorCodes.UniqueViolation &&
                      postgresException.ConstraintName == "IX_Payments_PayFastPaymentId")
            {
                _logger.LogWarning(
                    "Duplicate PayFast transaction rejected: {PayFastPaymentId}",
                    payFastId.ToString());

                return BadRequest(
                    "This PayFast transaction has already been processed.");
            }

            _logger.LogInformation(
                "Payment {PaymentReference} successfully confirmed.",
                payment.PaymentReference);

            return Ok();
        }

        // VERIFY PAYFAST SOURCE IP ADDRESS
        private static bool IsPayFastSource(IPAddress? address)
        {
            if (address == null)
            {
                return false;
            }

            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }

            if (address.AddressFamily !=
                AddressFamily.InterNetwork)
            {
                return false;
            }

            var allowedRanges = new[]
            {
                ("197.97.145.144", 28),
                ("41.74.179.192", 27),
                ("102.216.36.0", 28),
                ("102.216.36.128", 28),
                ("144.126.193.139", 32)
            };

            var addressBytes = address.GetAddressBytes();

            foreach (var range in allowedRanges)
            {
                var networkBytes =
                    IPAddress.Parse(range.Item1)
                        .GetAddressBytes();

                int prefixLength = range.Item2;
                int fullBytes = prefixLength / 8;
                int remainingBits = prefixLength % 8;

                bool matches = true;

                for (int i = 0; i < fullBytes; i++)
                {
                    if (addressBytes[i] != networkBytes[i])
                    {
                        matches = false;
                        break;
                    }
                }

                if (!matches)
                {
                    continue;
                }

                if (remainingBits > 0)
                {
                    int mask = 0xFF << (8 - remainingBits);

                    if ((addressBytes[fullBytes] & mask) !=
                        (networkBytes[fullBytes] & mask))
                    {
                        continue;
                    }
                }

                return true;
            }

            return false;
        }
    }
}
