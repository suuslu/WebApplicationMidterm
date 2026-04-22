using System.Security.Claims;
using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class DoctorDashboardModel : PageModel
{
    private readonly DatabaseHelper _databaseHelper;

    public DoctorDashboardModel(DatabaseHelper databaseHelper)
    {
        _databaseHelper = databaseHelper;
    }

    public DoctorItem Doctor { get; set; } = new DoctorItem();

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
            int doctorId = LoadDoctorDetails(userId);

            if (doctorId <= 0)
            {
                StatusMessage = "No doctor record is linked to this account.";
                StatusType = "error";
                return Page();
            }

            LoadAppointments(doctorId);
        }
        catch (Exception)
        {
            StatusMessage = "Doctor information could not be loaded. Check the database connection.";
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
            int changedRows = CancelDoctorAppointment(appointmentId, userId);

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

    private int LoadDoctorDetails(int userId)
    {
        using var connection = _databaseHelper.GetConnection();
        using var command = new NpgsqlCommand(
            @"SELECT d.doctor_id,
                     d.first_name,
                     d.last_name,
                     d.phone,
                     d.email,
                     d.department_id,
                     dep.department_name
              FROM users u
              INNER JOIN doctors d ON u.doctor_id = d.doctor_id
              INNER JOIN departments dep ON d.department_id = dep.department_id
              WHERE u.user_id = @UserId
              AND u.role = 'Doctor'",
            connection);

        command.Parameters.AddWithValue("@UserId", userId);

        connection.Open();

        using var reader = command.ExecuteReader();

        if (!reader.Read())
        {
            return 0;
        }

        Doctor = new DoctorItem
        {
            DoctorId = Convert.ToInt32(reader["doctor_id"]),
            FirstName = reader["first_name"].ToString() ?? string.Empty,
            LastName = reader["last_name"].ToString() ?? string.Empty,
            Phone = reader["phone"].ToString() ?? string.Empty,
            Email = reader["email"].ToString() ?? string.Empty,
            DepartmentId = Convert.ToInt32(reader["department_id"]),
            DepartmentName = reader["department_name"].ToString() ?? string.Empty
        };

        return Doctor.DoctorId;
    }

    private void LoadAppointments(int doctorId)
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
                     p.first_name || ' ' || p.last_name AS patient_name
              FROM appointments a
              INNER JOIN patients p ON a.patient_id = p.patient_id
              WHERE a.doctor_id = @DoctorId
              AND a.status = 'Scheduled'
              ORDER BY a.appointment_datetime",
            connection);

        command.Parameters.AddWithValue("@DoctorId", doctorId);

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
                PatientName = reader["patient_name"].ToString() ?? string.Empty,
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

    private int CancelDoctorAppointment(int appointmentId, int userId)
    {
        using var connection = _databaseHelper.GetConnection();
        using var command = new NpgsqlCommand(
            @"UPDATE appointments a
              SET status = 'Cancelled'
              FROM users u
              WHERE a.appointment_id = @AppointmentId
              AND a.doctor_id = u.doctor_id
              AND u.user_id = @UserId
              AND u.role = 'Doctor'
              AND a.appointment_datetime > @Now
              AND a.status = 'Scheduled'",
            connection);

        command.Parameters.AddWithValue("@AppointmentId", appointmentId);
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Now", DateTime.Now);

        connection.Open();

        return command.ExecuteNonQuery();
    }
}
