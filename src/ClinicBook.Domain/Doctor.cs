namespace ClinicBook.Domain;

public class Doctor
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Specialty { get; set; }
    public int AppointmentDurationMinutes { get; set; }
    public List<WorkingHours> WorkingHours { get; set; } = [];
}
