using System.ComponentModel.DataAnnotations;

namespace Livumile.Models
{
    public class Payment
    {
        public int Id { get; set; }

        [Required]
        public int AppointmentId { get; set; }

        public Appointment? Appointment { get; set; }

        [Required]
        public decimal Amount { get; set; }

        [Required]
        [MaxLength(100)]
        public string PaymentReference { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string PaymentStatus { get; set; } = "Pending";

        [Required]
        [MaxLength(30)]
        public string PaymentMethod { get; set; } = "PayFast";

        [MaxLength(100)]
        public string? PayFastPaymentId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? PaidAt { get; set; }
    }
}
