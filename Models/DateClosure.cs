using System.ComponentModel.DataAnnotations;

namespace Livumile.Models
{
    public class DateClosure
    {
        public int Id { get; set; }

        [Required]
        public DateOnly ClosedDate { get; set; }

        [MaxLength(250)]
        public string Reason { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
