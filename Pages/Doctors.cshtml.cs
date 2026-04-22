using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Models;
using KartalClinicAppointmentManagementSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class DoctorsModel : PageModel
{
    private readonly DatabaseHelper _databaseHelper;
    private readonly PasswordService _passwordService;

    public DoctorsModel(DatabaseHelper databaseHelper, PasswordService passwordService)
    {
        _databaseHelper = databaseHelper;
        _passwordService = passwordService;
    }

    public List<DoctorItem> Doctors { get; set; } = new List<DoctorItem>();

    public List<DepartmentItem> Departments { get; set; } = new List<DepartmentItem>();

    [BindProperty]
    public int DoctorId { get; set; }

    [BindProperty]
    public string FirstName { get; set; } = string.Empty;

    [BindProperty]
    public string LastName { get; set; } = string.Empty;

    [BindProperty]
    public string Phone { get; set; } = string.Empty;

    [BindProperty]
    public string Email { get; set; } = string.Empty;

    [BindProperty]
    public int DepartmentId { get; set; }

    [BindProperty]
    public string DoctorUsername { get; set; } = string.Empty;

    [BindProperty]
    public string DoctorPassword { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public int? EditId { get; set; }

    [TempData]
    public string StatusMessage { get; set; } = string.Empty;

    [TempData]
    public string StatusType { get; set; } = string.Empty;

    public void OnGet()
    {
        bool canReachDatabase = TryLoadDepartments() && TryLoadDoctors();

        if (canReachDatabase && EditId.HasValue)
        {
            TryLoadSelectedDoctor(EditId.Value);
        }
    }

    public IActionResult OnPostAdd()
    {
        TryLoadDepartments();

        if (!IsDoctorFormValid() || !IsDoctorLoginFormValid())
        {
            TryLoadDoctors();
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
                TryLoadDoctors();
                return Page();
            }

            int newDoctorId = InsertDoctor(connection, transaction);
            InsertDoctorUser(connection, transaction, newDoctorId);

            transaction.Commit();
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            StatusMessage = "This username or email is already used.";
            StatusType = "error";
            TryLoadDoctors();
            return Page();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            TryLoadDoctors();
            return Page();
        }

        StatusMessage = "Doctor and login account added successfully.";
        StatusType = "success";
        return RedirectToPage();
    }

    public IActionResult OnPostUpdate()
    {
        TryLoadDepartments();

        if (DoctorId <= 0)
        {
            StatusMessage = "Please select a doctor first.";
            StatusType = "error";
            TryLoadDoctors();
            return Page();
        }

        if (!IsDoctorFormValid())
        {
            TryLoadDoctors();
            return Page();
        }

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                @"UPDATE doctors
                  SET first_name = @FirstName,
                      last_name = @LastName,
                      phone = @Phone,
                      email = @Email,
                      department_id = @DepartmentId
                  WHERE doctor_id = @DoctorId",
                connection);

            command.Parameters.AddWithValue("@FirstName", FirstName.Trim());
            command.Parameters.AddWithValue("@LastName", LastName.Trim());
            command.Parameters.Add("@Phone", NpgsqlTypes.NpgsqlDbType.Varchar).Value = GetOptionalTextParameterValue(Phone);
            command.Parameters.Add("@Email", NpgsqlTypes.NpgsqlDbType.Varchar).Value = GetOptionalTextParameterValue(Email);
            command.Parameters.AddWithValue("@DepartmentId", DepartmentId);
            command.Parameters.AddWithValue("@DoctorId", DoctorId);

            connection.Open();
            command.ExecuteNonQuery();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            TryLoadDoctors();
            return Page();
        }

        StatusMessage = "Doctor updated successfully.";
        StatusType = "success";
        return RedirectToPage();
    }

    public IActionResult OnPostDelete()
    {
        TryLoadDepartments();

        if (DoctorId <= 0)
        {
            StatusMessage = "Please select a doctor first.";
            StatusType = "error";
            TryLoadDoctors();
            return Page();
        }

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                "DELETE FROM doctors WHERE doctor_id = @DoctorId",
                connection);

            command.Parameters.AddWithValue("@DoctorId", DoctorId);

            connection.Open();
            command.ExecuteNonQuery();

            StatusMessage = "Doctor deleted successfully.";
            StatusType = "success";
            return RedirectToPage();
        }
        catch (PostgresException ex) when (ex.SqlState == "23503")
        {
            StatusMessage = "This doctor cannot be removed because appointments are linked to it.";
            StatusType = "error";
            TryLoadDoctors();
            return Page();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            TryLoadDoctors();
            return Page();
        }
    }

    public IActionResult OnPostClear()
    {
        return RedirectToPage();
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
                         dep.department_name,
                         COALESCE(u.username, '') AS username
                  FROM doctors d
                  INNER JOIN departments dep ON d.department_id = dep.department_id
                  LEFT JOIN users u ON u.doctor_id = d.doctor_id AND u.role = 'Doctor'
                  ORDER BY d.doctor_id",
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
                    Username = reader["username"].ToString() ?? string.Empty,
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

    private bool TryLoadDepartments()
    {
        Departments.Clear();

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                @"SELECT department_id, department_name
                  FROM departments
                  ORDER BY department_name",
                connection);

            connection.Open();

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                Departments.Add(new DepartmentItem
                {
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

    private void TryLoadSelectedDoctor(int doctorId)
    {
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
                         COALESCE(u.username, '') AS username
                  FROM doctors d
                  LEFT JOIN users u ON u.doctor_id = d.doctor_id AND u.role = 'Doctor'
                  WHERE d.doctor_id = @DoctorId",
                connection);

            command.Parameters.AddWithValue("@DoctorId", doctorId);

            connection.Open();

            using var reader = command.ExecuteReader();

            if (reader.Read())
            {
                DoctorId = Convert.ToInt32(reader["doctor_id"]);
                FirstName = reader["first_name"].ToString() ?? string.Empty;
                LastName = reader["last_name"].ToString() ?? string.Empty;
                Phone = reader["phone"].ToString() ?? string.Empty;
                Email = reader["email"].ToString() ?? string.Empty;
                DepartmentId = Convert.ToInt32(reader["department_id"]);
                DoctorUsername = reader["username"].ToString() ?? string.Empty;
            }
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
        }
    }

    private bool IsDoctorFormValid()
    {
        if (string.IsNullOrWhiteSpace(FirstName) ||
            string.IsNullOrWhiteSpace(LastName))
        {
            StatusMessage = "Please fill in the required fields.";
            StatusType = "error";
            return false;
        }

        if (DepartmentId <= 0)
        {
            StatusMessage = "Please choose a department.";
            StatusType = "error";
            return false;
        }

        return true;
    }

    private bool IsDoctorLoginFormValid()
    {
        if (string.IsNullOrWhiteSpace(DoctorUsername) ||
            string.IsNullOrWhiteSpace(DoctorPassword))
        {
            StatusMessage = "Please enter a username and password for the doctor login.";
            StatusType = "error";
            return false;
        }

        return true;
    }

    private int InsertDoctor(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        using var command = new NpgsqlCommand(
            @"INSERT INTO doctors (first_name, last_name, phone, email, department_id)
              VALUES (@FirstName, @LastName, @Phone, @Email, @DepartmentId)
              RETURNING doctor_id",
            connection,
            transaction);

        command.Parameters.AddWithValue("@FirstName", FirstName.Trim());
        command.Parameters.AddWithValue("@LastName", LastName.Trim());
        command.Parameters.Add("@Phone", NpgsqlTypes.NpgsqlDbType.Varchar).Value = GetOptionalTextParameterValue(Phone);
        command.Parameters.Add("@Email", NpgsqlTypes.NpgsqlDbType.Varchar).Value = GetOptionalTextParameterValue(Email);
        command.Parameters.AddWithValue("@DepartmentId", DepartmentId);

        return Convert.ToInt32(command.ExecuteScalar());
    }

    private void InsertDoctorUser(NpgsqlConnection connection, NpgsqlTransaction transaction, int doctorId)
    {
        using var command = new NpgsqlCommand(
            @"INSERT INTO users (username, password, role, patient_id, doctor_id)
              VALUES (@Username, @Password, 'Doctor', NULL, @DoctorId)",
            connection,
            transaction);

        command.Parameters.AddWithValue("@Username", DoctorUsername.Trim());
        command.Parameters.AddWithValue("@Password", _passwordService.HashPassword(DoctorPassword));
        command.Parameters.AddWithValue("@DoctorId", doctorId);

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

        command.Parameters.AddWithValue("@Username", DoctorUsername.Trim());

        int count = Convert.ToInt32(command.ExecuteScalar());

        return count > 0;
    }

    private static object GetOptionalTextParameterValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DBNull.Value;
        }

        return value.Trim();
    }
}
