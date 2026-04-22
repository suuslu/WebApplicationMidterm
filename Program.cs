using KartalClinicAppointmentManagementSystem.Data;
using KartalClinicAppointmentManagementSystem.Services;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login";
        options.LogoutPath = "/Login";
        options.AccessDeniedPath = "/Login";
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
    options.AddPolicy("DoctorOnly", policy => policy.RequireRole("Doctor"));
    options.AddPolicy("PatientOnly", policy => policy.RequireRole("Patient"));
});
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AllowAnonymousToPage("/Login");
    options.Conventions.AllowAnonymousToPage("/Register");
    options.Conventions.AuthorizePage("/Index", "AdminOnly");
    options.Conventions.AuthorizePage("/Patients", "AdminOnly");
    options.Conventions.AuthorizePage("/Doctors", "AdminOnly");
    options.Conventions.AuthorizePage("/Departments", "AdminOnly");
    options.Conventions.AuthorizePage("/AppointmentCreate", "AdminOnly");
    options.Conventions.AuthorizePage("/AppointmentList", "AdminOnly");
    options.Conventions.AuthorizePage("/Appointments", "AdminOnly");
    options.Conventions.AuthorizePage("/DoctorDashboard", "DoctorOnly");
    options.Conventions.AuthorizePage("/PatientDashboard", "PatientOnly");
    options.Conventions.AddPageRoute("/AppointmentCreate", "CreateAppointment");
    options.Conventions.AddPageRoute("/AppointmentList", "ExistingAppointments");
    options.Conventions.AddPageRoute("/DoctorDashboard", "DoctorPage");
    options.Conventions.AddPageRoute("/PatientDashboard", "PatientPage");
});
builder.Services.AddSingleton<DatabaseHelper>();
builder.Services.AddSingleton<PasswordService>();

var app = builder.Build();

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();

app.Run();
