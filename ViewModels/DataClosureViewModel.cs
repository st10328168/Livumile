using System.ComponentModel.DataAnnotations;

namespace Livumile.ViewModels
{
    public class DateClosureViewModel
    {
        [Required(ErrorMessage = "Please select a date to close.")]
        public DateOnly? ClosedDate { get; set; }

        [StringLength(250, ErrorMessage = "The reason cannot exceed 250 characters.")]
        public string Reason { get; set; } = string.Empty;
    }
}
