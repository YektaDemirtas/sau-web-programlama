using VTS.Models;

namespace VTS.ViewModels.Home;

public class HomeIndexViewModel
{
    public Clinic? PrimaryClinic { get; set; }
    public int TotalClinicCount { get; set; }
    public List<VetService> Services { get; set; } = new();
    public List<Veterinarian> Veterinarians { get; set; } = new();

    // Oturum açan kullanıcıya özel hızlı özet
    public List<Pet> MyPets { get; set; } = new();
    public List<Appointment> UpcomingAppointments { get; set; } = new();
    public int PendingApprovalCount { get; set; }
}
