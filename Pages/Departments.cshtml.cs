using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class DepartmentsModel : PageModel
{
    private readonly DatabaseHelper _databaseHelper;

    public DepartmentsModel(DatabaseHelper databaseHelper)
    {
        _databaseHelper = databaseHelper;
    }

    public List<DepartmentItem> Departments { get; set; } = new List<DepartmentItem>();

    [BindProperty]
    public int DepartmentId { get; set; }

    [BindProperty]
    public string DepartmentName { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public int? EditId { get; set; }

    [TempData]
    public string StatusMessage { get; set; } = string.Empty;

    [TempData]
    public string StatusType { get; set; } = string.Empty;

    public void OnGet()
    {
        bool canReachDatabase = TryLoadDepartments();

        if (canReachDatabase && EditId.HasValue)
        {
            TryLoadSelectedDepartment(EditId.Value);
        }
    }

    public IActionResult OnPostAdd()
    {
        if (string.IsNullOrWhiteSpace(DepartmentName))
        {
            StatusMessage = "Please fill in the required fields.";
            StatusType = "error";
            TryLoadDepartments();
            return Page();
        }

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand("INSERT INTO departments (department_name) VALUES (@DepartmentName)", connection);

            command.Parameters.AddWithValue("@DepartmentName", DepartmentName.Trim());

            connection.Open();
            command.ExecuteNonQuery();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            TryLoadDepartments();
            return Page();
        }

        StatusMessage = "Department added successfully.";
        StatusType = "success";
        return RedirectToPage();
    }

    public IActionResult OnPostUpdate()
    {
        if (DepartmentId <= 0)
        {
            StatusMessage = "Please select a department first.";
            StatusType = "error";
            TryLoadDepartments();
            return Page();
        }

        if (string.IsNullOrWhiteSpace(DepartmentName))
        {
            StatusMessage = "Please fill in the required fields.";
            StatusType = "error";
            TryLoadDepartments();
            return Page();
        }

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                "UPDATE departments SET department_name = @DepartmentName WHERE department_id = @DepartmentId",
                connection);

            command.Parameters.AddWithValue("@DepartmentName", DepartmentName.Trim());
            command.Parameters.AddWithValue("@DepartmentId", DepartmentId);

            connection.Open();
            command.ExecuteNonQuery();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            TryLoadDepartments();
            return Page();
        }

        StatusMessage = "Department updated successfully.";
        StatusType = "success";
        return RedirectToPage();
    }

    public IActionResult OnPostDelete()
    {
        if (DepartmentId <= 0)
        {
            StatusMessage = "Please select a department first.";
            StatusType = "error";
            TryLoadDepartments();
            return Page();
        }

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                "DELETE FROM departments WHERE department_id = @DepartmentId",
                connection);

            command.Parameters.AddWithValue("@DepartmentId", DepartmentId);

            connection.Open();
            command.ExecuteNonQuery();

            StatusMessage = "Department deleted successfully.";
            StatusType = "success";
            return RedirectToPage();
        }
        catch (PostgresException ex) when (ex.SqlState == "23503")
        {
            StatusMessage = "This department cannot be removed because doctors are linked to it.";
            StatusType = "error";
            TryLoadDepartments();
            return Page();
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
            TryLoadDepartments();
            return Page();
        }
    }

    public IActionResult OnPostClear()
    {
        return RedirectToPage();
    }

    private bool TryLoadDepartments()
    {
        Departments.Clear();

        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                "SELECT department_id, department_name FROM departments ORDER BY department_id",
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

    private void TryLoadSelectedDepartment(int departmentId)
    {
        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                "SELECT department_id, department_name FROM departments WHERE department_id = @DepartmentId",
                connection);

            command.Parameters.AddWithValue("@DepartmentId", departmentId);

            connection.Open();

            using var reader = command.ExecuteReader();

            if (reader.Read())
            {
                DepartmentId = Convert.ToInt32(reader["department_id"]);
                DepartmentName = reader["department_name"].ToString() ?? string.Empty;
            }
        }
        catch (Exception)
        {
            StatusMessage = "The database could not be reached. Check appsettings.json and make sure PostgreSQL is running.";
            StatusType = "error";
        }
    }
}
