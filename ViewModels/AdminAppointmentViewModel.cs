namespace Livumile.ViewModels
{
    public class AdminAppointmentViewModel
    {
       
        public int Id { get; set; }

        public string CustomerName { get; set; } = string.Empty;

        public string CustomerEmail { get; set; } = string.Empty;

        public string ServiceName { get; set; } = string.Empty;

        public DateTime AppointmentDate { get; set; }
        public bool IsDateClosed { get; set; }

        public int DurationMinutes { get; set; }

        public string AppointmentType { get; set; } = string.Empty;

        public string AppointmentStatus { get; set; } = string.Empty;

        public decimal PaymentAmount { get; set; }

        public string PaymentStatus { get; set; } = "Not found";

        public string PaymentReference { get; set; } = string.Empty;
    }
}
