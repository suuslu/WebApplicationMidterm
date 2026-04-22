using System.Security.Claims;
using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class LoginModel : PageModel
{
    private readonly DatabaseHelper _databaseHelper;
    private readonly PasswordService _passwordService;

    public LoginModel(DatabaseHelper databaseHelper, PasswordService passwordService)
    {
        _databaseHelper = databaseHelper;
        _passwordService = passwordService;
    }

    [BindProperty]
    public string Username { get; set; } = string.Empty;

    [BindProperty]
    public string Password { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string ReturnUrl { get; set; } = string.Empty;

    public string StatusMessage { get; set; } = string.Empty;

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            string userRole = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
            return RedirectAfterLogin(userRole);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostLoginAsync()
    {
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            StatusMessage = "Please enter username and password.";
            return Page();
        }

        LoginUser loginUser;

        try
        {
            loginUser = FindLoginUser();
        }
        catch (Exception)
        {
            StatusMessage = "Login could not be checked. Make sure PostgreSQL is running and the users table has been created.";
            return Page();
        }

        if (loginUser == null || !_passwordService.VerifyPassword(loginUser.Password, Password, out bool shouldRehash))
        {
            StatusMessage = "Username or password is incorrect.";
            return Page();
        }

        if (shouldRehash)
        {
            TryUpdatePasswordHash(loginUser.UserId, _passwordService.HashPassword(Password));
        }

        string userRole = NormalizeRole(loginUser.Role);

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, loginUser.UserId.ToString()),
            new Claim(ClaimTypes.Name, loginUser.Username),
            new Claim(ClaimTypes.Role, userRole)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

        return RedirectAfterLogin(userRole);
    }

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage("/Login");
    }

    private IActionResult RedirectAfterLogin(string role)
    {
        if (role == "Admin")
        {
            return Redirect("/Index");
        }

        if (role == "Doctor")
        {
            return Redirect("/DoctorDashboard");
        }

        if (role == "Patient")
        {
            return Redirect("/PatientDashboard");
        }

        return Redirect("/Index");
    }

    private string NormalizeRole(string role)
    {
        if (string.Equals(role?.Trim(), "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return "Admin";
        }

        if (string.Equals(role?.Trim(), "Doctor", StringComparison.OrdinalIgnoreCase))
        {
            return "Doctor";
        }

        if (string.Equals(role?.Trim(), "Patient", StringComparison.OrdinalIgnoreCase))
        {
            return "Patient";
        }

        return role?.Trim() ?? string.Empty;
    }

    private LoginUser FindLoginUser()
    {
        using var connection = _databaseHelper.GetConnection();
        using var command = new NpgsqlCommand(
            @"SELECT user_id, username, password, role
              FROM users
              WHERE LOWER(username) = LOWER(@Username)",
            connection);

        command.Parameters.AddWithValue("@Username", Username.Trim());

        connection.Open();

        using var reader = command.ExecuteReader();

        if (!reader.Read())
        {
            return null;
        }

        return new LoginUser
        {
            UserId = Convert.ToInt32(reader["user_id"]),
            Username = reader["username"].ToString() ?? string.Empty,
            Password = reader["password"].ToString() ?? string.Empty,
            Role = reader["role"].ToString() ?? string.Empty
        };
    }

    private void TryUpdatePasswordHash(int userId, string passwordHash)
    {
        try
        {
            using var connection = _databaseHelper.GetConnection();
            using var command = new NpgsqlCommand(
                @"UPDATE users
                  SET password = @Password
                  WHERE user_id = @UserId",
                connection);

            command.Parameters.AddWithValue("@Password", passwordHash);
            command.Parameters.AddWithValue("@UserId", userId);

            connection.Open();
            command.ExecuteNonQuery();
        }
        catch (Exception)
        {
            // Keep login working even if the opportunistic password upgrade cannot be saved.
        }
    }

    private class LoginUser
    {
        public int UserId { get; set; }

        public string Username { get; set; } = string.Empty;

        public string Password { get; set; } = string.Empty;

        public string Role { get; set; } = string.Empty;
    }
}
