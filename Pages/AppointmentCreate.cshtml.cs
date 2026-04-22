using System.Security.Claims;
using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class AppointmentCreateModel : PageModel
{
    private readonly DatabaseHelper _databaseHelper;

    public AppointmentCreateModel(DatabaseHelper databaseHelper)
    {
        _databaseHelper = databaseHelper;
    }

    public List<PatientItem> Patients { get; set; } = new List<PatientItem>();

    public List<DoctorItem> Doctors { get; set; } = new List<DoctorItem>();

    [BindProperty]
    public int PatientId { get; set; }

    [BindProperty]
    public int DoctorId { get; set; }

    [BindProperty]
    public string AppointmentDateTimeText { get; set; } = string.Empty;

    public string MinimumAppointmentTime { get; set; } = string.Empty;

    [TempData]
    public string StatusMessage { get; set; } = string.Empty;

    [TempData]
    public string StatusType { get; set; } = string.Empty;

    public void OnGet()
    {
        SetMinimumAppointmentTime();
        TryLoadPatients();
        TryLoadDoctors();
    }

    public IActionResult OnPostCreate()
    {
        SetMinimumAppointmentTime();
        TryLoadPatients();
        TryLoadDoctors();

        if (!TryValidateAppointmentForm(out DateTime appointmentDateTime))
        {
            return Page();
        }

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var duplicateCommand = new NpgsqlCommand(
                @"SELECT COUNT(*)
                  FROM appointments
                  WHERE doctor_id = @DoctorId
                  AND appointment_datetime = @AppointmentDateTime",
                connection);

            duplicateCommand.Parameters.AddWithValue("@DoctorId", DoctorId);
            duplicateCommand.Parameters.AddWithValue("@AppointmentDateTime", appointmentDateTime);

            connection.Open();

            int existingCount = Convert.ToInt32(duplicateCommand.ExecuteScalar());

            if (existingCount > 0)
            {
                StatusMessage = "This doctor already has an appointment at that time.";
                StatusType = "error";
                return Page();
            }

            int createdByUserId = GetCurrentUserId();

            if (createdByUserId <= 0)
            {
                StatusMessage = "Login information could not be found. Please log in again.";
                StatusType = "error";
                return Page();
            }

            using var insertCommand = new NpgsqlCommand(
                @"INSERT INTO appointments (patient_id, doctor_id, appointment_datetime, created_by_user_id)
                  VALUES (@PatientId, @DoctorId, @AppointmentDateTime, @CreatedByUserId)",
                connection);

            insertCommand.Parameters.AddWithValue("@PatientId", PatientId);
            insertCommand.Parameters.AddWithValue("@DoctorId", DoctorId);
            insertCommand.Parameters.AddWithValue("@AppointmentDateTime", appointmentDateTime);
            insertCommand.Parameters.AddWithValue("@CreatedByUserId", createdByUserId);

            insertCommand.ExecuteNonQuery();
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            StatusMessage = "This doctor already has an appointment at that time.";
            StatusType = "error";
            return Page();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            return Page();
        }

        StatusMessage = "Appointment created successfully.";
        StatusType = "success";
        return RedirectToPage();
    }

    public IActionResult OnPostClear()
    {
        return RedirectToPage();
    }

    private bool TryLoadPatients()
    {
        Patients.Clear();

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                @"SELECT patient_id, first_name, last_name, phone, email, date_of_birth
                  FROM patients
                  ORDER BY first_name, last_name",
                connection);

            connection.Open();

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                Patients.Add(new PatientItem
                {
                    PatientId = Convert.ToInt32(reader["patient_id"]),
                    FirstName = reader["first_name"].ToString() ?? string.Empty,
                    LastName = reader["last_name"].ToString() ?? string.Empty,
                    Phone = reader["phone"].ToString() ?? string.Empty,
                    Email = reader["email"].ToString() ?? string.Empty,
                    DateOfBirth = GetNullableDate(reader["date_of_birth"])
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

    private bool TryLoadDoctors()
    {
        Doctors.Clear();

        try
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
                  FROM doctors d
                  INNER JOIN departments dep ON d.department_id = dep.department_id
                  ORDER BY d.first_name, d.last_name",
                connection);

            connection.Open();

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                Doctors.Add(new DoctorItem
                {
                    DoctorId = Convert.ToInt32(reader["doctor_id"]),
                    FirstName = reader["first_name"].ToString() ?? string.Empty,
                    LastName = reader["last_name"].ToString() ?? string.Empty,
                    Phone = reader["phone"].ToString() ?? string.Empty,
                    Email = reader["email"].ToString() ?? string.Empty,
                    DepartmentId = Convert.ToInt32(reader["department_id"]),
                    DepartmentName = reader["department_name"].ToString() ?? string.Empty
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

    private bool TryValidateAppointmentForm(out DateTime appointmentDateTime)
    {
        appointmentDateTime = DateTime.MinValue;

        if (PatientId <= 0 || DoctorId <= 0)
        {
            StatusMessage = "Please select both a patient and a doctor.";
            StatusType = "error";
            return false;
        }

        if (string.IsNullOrWhiteSpace(AppointmentDateTimeText))
        {
            StatusMessage = "Please choose an appointment date and time.";
            StatusType = "error";
            return false;
        }

        if (!DateTime.TryParse(AppointmentDateTimeText, out appointmentDateTime))
        {
            StatusMessage = "Please enter a valid appointment date and time.";
            StatusType = "error";
            return false;
        }

        if (appointmentDateTime <= DateTime.Now)
        {
            StatusMessage = "Please choose a future appointment time.";
            StatusType = "error";
            return false;
        }

        return true;
    }

    private void SetMinimumAppointmentTime()
    {
        MinimumAppointmentTime = DateTime.Now.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm");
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
