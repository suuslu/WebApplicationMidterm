using System.Security.Claims;
using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class RegisterModel : PageModel
{
    private readonly DatabaseHelper _databaseHelper;
    private readonly PasswordService _passwordService;

    public RegisterModel(DatabaseHelper databaseHelper, PasswordService passwordService)
    {
        _databaseHelper = databaseHelper;
        _passwordService = passwordService;
    }

    [BindProperty]
    public string Username { get; set; } = string.Empty;

    [BindProperty]
    public string Password { get; set; } = string.Empty;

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

    public string StatusMessage { get; set; } = string.Empty;

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            string userRole = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

            if (userRole == "Doctor")
            {
                return Redirect("/DoctorDashboard");
            }

            if (userRole == "Patient")
            {
                return Redirect("/PatientDashboard");
            }

            return Redirect("/Index");
        }

        return Page();
    }

    public IActionResult OnPostRegister()
    {
        if (!IsRegisterFormValid(out DateTime? dateOfBirth))
        {
            return Page();
        }

        try
        {
            if (UsernameExists())
            {
                StatusMessage = "This username is already used.";
                return Page();
            }

            using var connection = _databaseHelper.GetConnection();
            connection.Open();

            using var transaction = connection.BeginTransaction();

            int patientId = InsertPatient(connection, transaction, dateOfBirth);
            InsertPatientUser(connection, transaction, patientId);

            transaction.Commit();
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            StatusMessage = "This username is already used.";
            return Page();
        }
        catch (Exception)
        {
            StatusMessage = "Registration could not be saved. Check PostgreSQL and make sure the users table exists.";
            return Page();
        }

        return RedirectToPage("/Login");
    }

    private bool IsRegisterFormValid(out DateTime? dateOfBirth)
    {
        dateOfBirth = null;

        if (string.IsNullOrWhiteSpace(Username) ||
            string.IsNullOrWhiteSpace(Password) ||
            string.IsNullOrWhiteSpace(FirstName) ||
            string.IsNullOrWhiteSpace(LastName) ||
            string.IsNullOrWhiteSpace(Phone) ||
            string.IsNullOrWhiteSpace(Email))
        {
            StatusMessage = "Please fill in all fields.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(DateOfBirthText))
        {
            if (!DateTime.TryParse(DateOfBirthText, out DateTime parsedDate))
            {
                StatusMessage = "Please enter a valid date of birth.";
                return false;
            }

            dateOfBirth = parsedDate.Date;
        }

        return true;
    }

    private bool UsernameExists()
    {
        using var connection = _databaseHelper.GetConnection();
        using var command = new NpgsqlCommand(
            @"SELECT COUNT(*)
              FROM users
              WHERE LOWER(username) = LOWER(@Username)",
            connection);

        command.Parameters.AddWithValue("@Username", Username.Trim());

        connection.Open();

        int count = Convert.ToInt32(command.ExecuteScalar());

        return count > 0;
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

        command.Parameters.AddWithValue("@Username", Username.Trim());
        command.Parameters.AddWithValue("@Password", _passwordService.HashPassword(Password));
        command.Parameters.AddWithValue("@PatientId", patientId);

        command.ExecuteNonQuery();
    }

    private static object GetDateParameterValue(DateTime? date)
    {
        if (date.HasValue)
        {
            return DateOnly.FromDateTime(date.Value);
        }

        return DBNull.Value;
    }
}
