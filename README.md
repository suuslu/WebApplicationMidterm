# Kartal Clinic Appointment Management System

ASP.NET Core Razor Pages application for managing a small clinic's patients, doctors, departments, and appointments.

## Local Setup

1. Install .NET 10 SDK and PostgreSQL.
2. Create the PostgreSQL database and tables used by the application.
   The `users.password` column should allow at least 45 characters, for example `varchar(100)` or `text`.
3. Create a local `appsettings.Development.json` from `appsettings.Development.example.json`.
4. Put your own local PostgreSQL connection string in `appsettings.Development.json`.
5. Run the app:

```bash
dotnet run --project KartalClinicAppointmentManagementSystem.csproj
```

`appsettings.Development.json` is ignored by git so local database credentials are not committed.
