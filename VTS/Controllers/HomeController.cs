using System.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Data;
using VTS.Models;
using VTS.ViewModels.Home;

namespace VTS.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public HomeController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        var model = new HomeIndexViewModel
        {
            PrimaryClinic = await _context.Clinics.OrderBy(c => c.Id).FirstOrDefaultAsync(),
            TotalClinicCount = await _context.Clinics.CountAsync(),
            Services = await _context.VetServices
                .Include(s => s.Clinic)
                .Where(s => s.IsActive)
                .OrderBy(s => s.Name)
                .ToListAsync(),
            Veterinarians = await _context.Veterinarians
                .Include(v => v.Clinic)
                .Include(v => v.Availabilities.Where(a => a.IsActive))
                .Include(v => v.VeterinarianServices)
                    .ThenInclude(vs => vs.VetService)
                .Where(v => v.IsActive)
                .OrderBy(v => v.FullName)
                .ToListAsync()
        };

        if (User.Identity?.IsAuthenticated == true)
        {
            var userId = _userManager.GetUserId(User);

            if (User.IsInRole(AppRoles.Member) && !string.IsNullOrEmpty(userId))
            {
                model.MyPets = await _context.Pets
                    .Include(p => p.Vaccinations)
                    .Where(p => p.OwnerId == userId)
                    .OrderBy(p => p.Name)
                    .ToListAsync();

                model.UpcomingAppointments = await _context.Appointments
                    .Include(a => a.Pet)
                    .Include(a => a.VetService)
                    .Include(a => a.Veterinarian)
                    .Where(a =>
                        a.Pet != null &&
                        a.Pet.OwnerId == userId &&
                        a.AppointmentDate >= today &&
                        (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved))
                    .OrderBy(a => a.AppointmentDate)
                    .ThenBy(a => a.StartTime)
                    .Take(5)
                    .ToListAsync();
            }
            else if (User.IsInRole(AppRoles.Veterinarian) && !string.IsNullOrEmpty(userId))
            {
                model.UpcomingAppointments = await _context.Appointments
                    .Include(a => a.Pet)
                    .Include(a => a.VetService)
                    .Include(a => a.Veterinarian)
                    .Where(a =>
                        a.Veterinarian != null &&
                        a.Veterinarian.UserId == userId &&
                        (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved))
                    .OrderBy(a => a.AppointmentDate)
                    .ThenBy(a => a.StartTime)
                    .Take(5)
                    .ToListAsync();

                model.PendingApprovalCount = model.UpcomingAppointments
                    .Count(a => a.Status == AppointmentStatus.Pending);
            }
            else if (User.IsInRole(AppRoles.Admin))
            {
                model.PendingApprovalCount = await _context.Appointments
                    .CountAsync(a => a.Status == AppointmentStatus.Pending);
            }
        }

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
