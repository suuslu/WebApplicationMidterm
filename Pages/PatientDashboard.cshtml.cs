using System.Security.Claims;
using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class PatientDashboardModel : PageModel
{
    private readonly DatabaseHelper _databaseHelper;

    public PatientDashboardModel(DatabaseHelper databaseHelper)
    {
        _databaseHelper = databaseHelper;
    }

    public PatientItem Patient { get; set; } = new PatientItem();

    public List<AppointmentItem> UpcomingAppointments { get; set; } = new List<AppointmentItem>();

    public List<AppointmentItem> PastAppointments { get; set; } = new List<AppointmentItem>();

    [TempData]
    public string StatusMessage { get; set; } = string.Empty;

    [TempData]
    public string StatusType { get; set; } = string.Empty;

    public IActionResult OnGet()
    {
        int userId = GetCurrentUserId();

        if (userId <= 0)
        {
            return RedirectToPage("/Login");
        }

        try
        {
            int patientId = LoadPatientDetails(userId);

            if (patientId <= 0)
            {
                StatusMessage = "No patient record is linked to this account.";
                StatusType = "error";
                return Page();
            }

            LoadAppointments(patientId);
        }
        catch (Exception)
        {
            StatusMessage = "Patient information could not be loaded. Check the database connection.";
            StatusType = "error";
        }

        return Page();
    }

    public IActionResult OnPostCancel(int appointmentId)
    {
        int userId = GetCurrentUserId();

        if (userId <= 0)
        {
            return RedirectToPage("/Login");
        }

        if (appointmentId <= 0)
        {
            StatusMessage = "Please choose an appointment to cancel.";
            StatusType = "error";
            return RedirectToPage();
        }

        try
        {
            int changedRows = CancelPatientAppointment(appointmentId, userId);

            if (changedRows == 0)
            {
                StatusMessage = "Only your own future scheduled appointments can be cancelled.";
                StatusType = "error";
                return RedirectToPage();
            }
        }
        catch (Exception)
        {
            StatusMessage = "The appointment could not be cancelled. Check the database connection.";
            StatusType = "error";
            return RedirectToPage();
        }

        StatusMessage = "Appointment cancelled successfully.";
        StatusType = "success";
        return RedirectToPage();
    }

    private int GetCurrentUserId()
    {
        string userIdText = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        if (int.TryParse(userIdText, out int userId))
        {
            return userId;
        }

        return 0;
    }

    private int LoadPatientDetails(int userId)
    {
        using var connection = _databaseHelper.GetConnection();
        using var command = new NpgsqlCommand(
            @"SELECT p.patient_id,
                     p.first_name,
                     p.last_name,
                     p.phone,
                     p.email,
                     p.date_of_birth
              FROM users u
              INNER JOIN patients p ON u.patient_id = p.patient_id
              WHERE u.user_id = @UserId
              AND u.role = 'Patient'",
            connection);

        command.Parameters.AddWithValue("@UserId", userId);

        connection.Open();

        using var reader = command.ExecuteReader();

        if (!reader.Read())
        {
            return 0;
        }

        Patient = new PatientItem
        {
            PatientId = Convert.ToInt32(reader["patient_id"]),
            FirstName = reader["first_name"].ToString() ?? string.Empty,
            LastName = reader["last_name"].ToString() ?? string.Empty,
            Phone = reader["phone"].ToString() ?? string.Empty,
            Email = reader["email"].ToString() ?? string.Empty,
            DateOfBirth = GetNullableDate(reader["date_of_birth"])
        };

        return Patient.PatientId;
    }

    private void LoadAppointments(int patientId)
    {
        UpcomingAppointments.Clear();
        PastAppointments.Clear();

        using var connection = _databaseHelper.GetConnection();
        using var command = new NpgsqlCommand(
            @"SELECT a.appointment_id,
                     a.patient_id,
                     a.doctor_id,
                     a.appointment_datetime,
                     a.status,
                     a.notes,
                     d.first_name || ' ' || d.last_name AS doctor_name,
                     COALESCE(dep.department_name, '') AS department_name
              FROM appointments a
              INNER JOIN doctors d ON a.doctor_id = d.doctor_id
              LEFT JOIN departments dep ON d.department_id = dep.department_id
              WHERE a.patient_id = @PatientId
              AND a.status = 'Scheduled'
              ORDER BY a.appointment_datetime",
            connection);

        command.Parameters.AddWithValue("@PatientId", patientId);

        connection.Open();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            var appointment = new AppointmentItem
            {
                AppointmentId = Convert.ToInt32(reader["appointment_id"]),
                PatientId = Convert.ToInt32(reader["patient_id"]),
                DoctorId = Convert.ToInt32(reader["doctor_id"]),
                AppointmentDateTime = Convert.ToDateTime(reader["appointment_datetime"]),
                DoctorName = reader["doctor_name"].ToString() ?? string.Empty,
                DepartmentName = reader["department_name"].ToString() ?? string.Empty,
                Status = reader["status"].ToString() ?? string.Empty,
                Notes = reader["notes"].ToString() ?? string.Empty
            };

            if (appointment.AppointmentDateTime >= DateTime.Now)
            {
                UpcomingAppointments.Add(appointment);
            }
            else
            {
                PastAppointments.Add(appointment);
            }
        }
    }

    private int CancelPatientAppointment(int appointmentId, int userId)
    {
        using var connection = _databaseHelper.GetConnection();
        using var command = new NpgsqlCommand(
            @"UPDATE appointments a
              SET status = 'Cancelled'
              FROM users u
              WHERE a.appointment_id = @AppointmentId
              AND a.patient_id = u.patient_id
              AND u.user_id = @UserId
              AND u.role = 'Patient'
              AND a.appointment_datetime > @Now
              AND a.status = 'Scheduled'",
            connection);

        command.Parameters.AddWithValue("@AppointmentId", appointmentId);
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Now", DateTime.Now);

        connection.Open();

        return command.ExecuteNonQuery();
    }

    private static DateTime? GetNullableDate(object value)
    {
        if (value == DBNull.Value)
        {
            return null;
        }

        if (value is DateOnly dateOnly)
        {
            return dateOnly.ToDateTime(TimeOnly.MinValue);
        }

        if (value is DateTime dateTime)
        {
            return dateTime;
        }

        return Convert.ToDateTime(value);
    }
}
