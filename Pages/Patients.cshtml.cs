using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Models;
using KartalClinicAppointmentManagementSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class PatientsModel : PageModel
{
    private readonly DatabaseHelper _databaseHelper;
    private readonly PasswordService _passwordService;

    public PatientsModel(DatabaseHelper databaseHelper, PasswordService passwordService)
    {
        _databaseHelper = databaseHelper;
        _passwordService = passwordService;
    }

    public List<PatientItem> Patients { get; set; } = new List<PatientItem>();

    [BindProperty]
    public int PatientId { get; set; }

    [BindProperty]
    public string FirstName { get; set; } = string.Empty;

    [BindProperty]
    public string LastName { get; set; } = string.Empty;

    [BindProperty]
    public string Phone { get; set; } = string.Empty;

    [BindProperty]
    public string Email { get; set; } = string.Empty;

    [BindProperty]
    public string DateOfBirthText { get; set; } = string.Empty;

    [BindProperty]
    public string PatientUsername { get; set; } = string.Empty;

    [BindProperty]
    public string PatientPassword { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public int? EditId { get; set; }

    [TempData]
    public string StatusMessage { get; set; } = string.Empty;

    [TempData]
    public string StatusType { get; set; } = string.Empty;

    public void OnGet()
    {
        bool canReachDatabase = TryLoadPatients();

        if (canReachDatabase && EditId.HasValue)
        {
            TryLoadSelectedPatient(EditId.Value);
        }
    }

    public IActionResult OnPostAdd()
    {
        if (!IsPatientFormValid(out DateTime? dateOfBirth) || !IsPatientLoginFormValid())
        {
            TryLoadPatients();
            return Page();
        }

        try
        {
            using var connection = _databaseHelper.GetConnection();
            connection.Open();

            using var transaction = connection.BeginTransaction();

            if (UsernameExists(connection, transaction))
            {
                StatusMessage = "This username is already used.";
                StatusType = "error";
                TryLoadPatients();
                return Page();
            }

            int newPatientId = InsertPatient(connection, transaction, dateOfBirth);
            InsertPatientUser(connection, transaction, newPatientId);

            transaction.Commit();
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            StatusMessage = "This username or email is already used.";
            StatusType = "error";
            TryLoadPatients();
            return Page();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            TryLoadPatients();
            return Page();
        }

        StatusMessage = "Patient and login account added successfully.";
        StatusType = "success";
        return RedirectToPage();
    }

    public IActionResult OnPostUpdate()
    {
        if (PatientId <= 0)
        {
            StatusMessage = "Please select a patient first.";
            StatusType = "error";
            TryLoadPatients();
            return Page();
        }

        if (!IsPatientFormValid(out DateTime? dateOfBirth))
        {
            TryLoadPatients();
            return Page();
        }

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                @"UPDATE patients
                  SET first_name = @FirstName,
                      last_name = @LastName,
                      phone = @Phone,
                      email = @Email,
                      date_of_birth = @DateOfBirth
                  WHERE patient_id = @PatientId",
                connection);

            command.Parameters.AddWithValue("@FirstName", FirstName.Trim());
            command.Parameters.AddWithValue("@LastName", LastName.Trim());
            command.Parameters.AddWithValue("@Phone", Phone.Trim());
            command.Parameters.AddWithValue("@Email", Email.Trim());
            command.Parameters.Add("@DateOfBirth", NpgsqlTypes.NpgsqlDbType.Date).Value = GetDateParameterValue(dateOfBirth);
            command.Parameters.AddWithValue("@PatientId", PatientId);

            connection.Open();
            command.ExecuteNonQuery();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            TryLoadPatients();
            return Page();
        }

        StatusMessage = "Patient updated successfully.";
        StatusType = "success";
        return RedirectToPage();
    }

    public IActionResult OnPostDelete()
    {
        if (PatientId <= 0)
        {
            StatusMessage = "Please select a patient first.";
            StatusType = "error";
            TryLoadPatients();
            return Page();
        }

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                "DELETE FROM patients WHERE patient_id = @PatientId",
                connection);

            command.Parameters.AddWithValue("@PatientId", PatientId);

            connection.Open();
            command.ExecuteNonQuery();

            StatusMessage = "Patient deleted successfully.";
            StatusType = "success";
            return RedirectToPage();
        }
        catch (PostgresException ex) when (ex.SqlState == "23503")
        {
            StatusMessage = "This patient cannot be removed because appointments are linked to it.";
            StatusType = "error";
            TryLoadPatients();
            return Page();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            TryLoadPatients();
            return Page();
        }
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
                @"SELECT p.patient_id,
                         p.first_name,
                         p.last_name,
                         p.phone,
                         p.email,
                         p.date_of_birth,
                         COALESCE(u.username, '') AS username
                  FROM patients p
                  LEFT JOIN users u ON u.patient_id = p.patient_id AND u.role = 'Patient'
                  ORDER BY p.patient_id",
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
                    Username = reader["username"].ToString() ?? string.Empty,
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

    private void TryLoadSelectedPatient(int patientId)
    {
        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                @"SELECT p.patient_id,
                         p.first_name,
                         p.last_name,
                         p.phone,
                         p.email,
                         p.date_of_birth,
                         COALESCE(u.username, '') AS username
                  FROM patients p
                  LEFT JOIN users u ON u.patient_id = p.patient_id AND u.role = 'Patient'
                  WHERE p.patient_id = @PatientId",
                connection);

            command.Parameters.AddWithValue("@PatientId", patientId);

            connection.Open();

            using var reader = command.ExecuteReader();

            if (reader.Read())
            {
                PatientId = Convert.ToInt32(reader["patient_id"]);
                FirstName = reader["first_name"].ToString() ?? string.Empty;
                LastName = reader["last_name"].ToString() ?? string.Empty;
                Phone = reader["phone"].ToString() ?? string.Empty;
                Email = reader["email"].ToString() ?? string.Empty;
                DateOfBirthText = GetNullableDate(reader["date_of_birth"])?.ToString("yyyy-MM-dd") ?? string.Empty;
                PatientUsername = reader["username"].ToString() ?? string.Empty;
            }
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
        }
    }

    private bool IsPatientFormValid(out DateTime? dateOfBirth)
    {
        dateOfBirth = null;

        if (string.IsNullOrWhiteSpace(FirstName) ||
            string.IsNullOrWhiteSpace(LastName) ||
            string.IsNullOrWhiteSpace(Phone) ||
            string.IsNullOrWhiteSpace(Email))
        {
            StatusMessage = "Please fill in the required fields.";
            StatusType = "error";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(DateOfBirthText))
        {
            if (!DateTime.TryParse(DateOfBirthText, out DateTime parsedDate))
            {
                StatusMessage = "Please enter a valid date of birth.";
                StatusType = "error";
                return false;
            }

            dateOfBirth = parsedDate.Date;
        }

        return true;
    }

    private bool IsPatientLoginFormValid()
    {
        if (string.IsNullOrWhiteSpace(PatientUsername) ||
            string.IsNullOrWhiteSpace(PatientPassword))
        {
            StatusMessage = "Please enter a username and password for the patient login.";
            StatusType = "error";
            return false;
        }

        return true;
    }

    private int InsertPatient(NpgsqlConnection connection, NpgsqlTransaction transaction, DateTime? dateOfBirth)
    {
        using var command = new NpgsqlCommand(
            @"INSERT INTO patients (first_name, last_name, phone, email, date_of_birth)
              VALUES (@FirstName, @LastName, @Phone, @Email, @DateOfBirth)
              RETURNING patient_id",
            connection,
            transaction);

        command.Parameters.AddWithValue("@FirstName", FirstName.Trim());
        command.Parameters.AddWithValue("@LastName", LastName.Trim());
        command.Parameters.AddWithValue("@Phone", Phone.Trim());
        command.Parameters.AddWithValue("@Email", Email.Trim());
        command.Parameters.Add("@DateOfBirth", NpgsqlTypes.NpgsqlDbType.Date).Value = GetDateParameterValue(dateOfBirth);

        return Convert.ToInt32(command.ExecuteScalar());
    }

    private void InsertPatientUser(NpgsqlConnection connection, NpgsqlTransaction transaction, int patientId)
    {
        using var command = new NpgsqlCommand(
            @"INSERT INTO users (username, password, role, patient_id, doctor_id)
              VALUES (@Username, @Password, 'Patient', @PatientId, NULL)",
            connection,
            transaction);

        command.Parameters.AddWithValue("@Username", PatientUsername.Trim());
        command.Parameters.AddWithValue("@Password", _passwordService.HashPassword(PatientPassword));
        command.Parameters.AddWithValue("@PatientId", patientId);

        command.ExecuteNonQuery();
    }

    private bool UsernameExists(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        using var command = new NpgsqlCommand(
            @"SELECT COUNT(*)
              FROM users
              WHERE LOWER(username) = LOWER(@Username)",
            connection,
            transaction);

        command.Parameters.AddWithValue("@Username", PatientUsername.Trim());

        int count = Convert.ToInt32(command.ExecuteScalar());

        return count > 0;
    }

    private static object GetDateParameterValue(DateTime? date)
    {
        if (date.HasValue)
        {
            return DateOnly.FromDateTime(date.Value);
        }

        return DBNull.Value;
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
