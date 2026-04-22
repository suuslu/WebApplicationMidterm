namespace KartalClinicAppointmentManagementSystem.Models;

public class PatientItem
{
    public int PatientId { get; set; }

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public DateTime? DateOfBirth { get; set; }
}
