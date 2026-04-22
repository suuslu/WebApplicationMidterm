using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class IndexModel : PageModel
{
    public string CurrentDateText { get; set; } = string.Empty;

    public IActionResult OnGet()
    {
        if (User.IsInRole("Patient"))
        {
            return RedirectToPage("/PatientDashboard");
        }

        if (User.IsInRole("Doctor"))
        {
            return RedirectToPage("/DoctorDashboard");
        }

        CurrentDateText = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        return Page();
    }
}
