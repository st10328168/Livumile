using System.ComponentModel.DataAnnotations;

namespace Livumile.ViewModels
{
    public class BookAppointmentViewModel
    {
        [Required]
        public int ServiceId { get; set; }

        [Required(ErrorMessage = "Please select an appointment date.")]
        [DataType(DataType.Date)]
        public DateOnly? AppointmentDate { get; set; }

        [Required(ErrorMessage = "Please select an appointment type.")]
        [RegularExpression(
            "^(Online|InPerson)$",
            ErrorMessage = "Please select a valid appointment type.")]
        public string AppointmentType { get; set; } = string.Empty;
    }
}
