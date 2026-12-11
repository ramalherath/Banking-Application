using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BankWebApp.Views.Home
{
    // This appears to be a Razor Page model, but AdminDashboard is handled by the controller.
    // If you want this as a Page, rename the file to AdminDashboard.cshtml and adjust routing.
    // For now, keeping it as a placeholder since AdminDashboard is in the controller.
    public class AdminDashboardModel : PageModel
    {
        public void OnGet()
        {
            // No action needed if using controller-based AdminDashboard
        }
    }
}