using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class AppointmentListModel : PageModel
{
    private readonly DatabaseHelper _databaseHelper;

    public AppointmentListModel(DatabaseHelper databaseHelper)
    {
        _databaseHelper = databaseHelper;
    }

    public List<AppointmentItem> Appointments { get; set; } = new List<AppointmentItem>();

    [TempData]
    public string StatusMessage { get; set; } = string.Empty;

    [TempData]
    public string StatusType { get; set; } = string.Empty;

    public void OnGet()
    {
        TryLoadAppointments();
    }

    public IActionResult OnPostCancel(int appointmentId)
    {
        if (!User.IsInRole("Admin"))
        {
            return Forbid();
        }

        if (appointmentId <= 0)
        {
            StatusMessage = "Please choose an appointment to cancel.";
            StatusType = "error";
            return RedirectToPage();
        }

        try
        {
            int changedRows = CancelAppointment(appointmentId);

            if (changedRows == 0)
            {
                StatusMessage = "Only future scheduled appointments can be cancelled.";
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

    private bool TryLoadAppointments()
    {
        Appointments.Clear();

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                @"SELECT a.appointment_id,
                         a.patient_id,
                         a.doctor_id,
                         a.appointment_datetime,
                         a.status,
                         a.notes,
                         a.created_by_user_id,
                         p.first_name || ' ' || p.last_name AS patient_name,
                         d.first_name || ' ' || d.last_name AS doctor_name,
                         dep.department_name
                  FROM appointments a
                  INNER JOIN patients p ON a.patient_id = p.patient_id
                  INNER JOIN doctors d ON a.doctor_id = d.doctor_id
                  INNER JOIN departments dep ON d.department_id = dep.department_id
                  WHERE a.status = 'Scheduled'
                  ORDER BY a.appointment_datetime",
                connection);

            connection.Open();

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                Appointments.Add(new AppointmentItem
                {
                    AppointmentId = Convert.ToInt32(reader["appointment_id"]),
                    PatientId = Convert.ToInt32(reader["patient_id"]),
                    DoctorId = Convert.ToInt32(reader["doctor_id"]),
                    AppointmentDateTime = Convert.ToDateTime(reader["appointment_datetime"]),
                    PatientName = reader["patient_name"].ToString() ?? string.Empty,
                    DoctorName = reader["doctor_name"].ToString() ?? string.Empty,
                    DepartmentName = reader["department_name"].ToString() ?? string.Empty,
                    Status = reader["status"].ToString() ?? string.Empty,
                    Notes = reader["notes"].ToString() ?? string.Empty,
                    CreatedByUserId = Convert.ToInt32(reader["created_by_user_id"])
                });
            }

            return true;
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            return false;
        }
    }

    private int CancelAppointment(int appointmentId)
    {
        using var connection = _databaseHelper.GetConnection();
        using var command = new NpgsqlCommand(
            @"UPDATE appointments
              SET status = 'Cancelled'
              WHERE appointment_id = @AppointmentId
              AND appointment_datetime > @Now
              AND status = 'Scheduled'",
            connection);

        command.Parameters.AddWithValue("@AppointmentId", appointmentId);
        command.Parameters.AddWithValue("@Now", DateTime.Now);

        connection.Open();

        return command.ExecuteNonQuery();
    }
}
