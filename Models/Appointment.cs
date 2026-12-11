using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace Livumile.Models
{
    public class Appointment
    {
        public int Id { get; set; }

        [Required]
        public string CustomerId { get; set; } = string.Empty;

        public IdentityUser? Customer { get; set; }

        [Required]
        public int ServiceId { get; set; }

        public Service? Service { get; set; }

        [Required]
        public DateTime AppointmentDate { get; set; }

        [Required]
        public string AppointmentType { get; set; } = "Not specified";

        [Required]
        public string Status { get; set; } = "Pending";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
