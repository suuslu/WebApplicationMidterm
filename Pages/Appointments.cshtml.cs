using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KartalClinicAppointmentManagementSystem.Pages;

public class AppointmentsModel : PageModel
{
    public IActionResult OnGet()
    {
        return RedirectToPage("/AppointmentCreate");
    }
}
