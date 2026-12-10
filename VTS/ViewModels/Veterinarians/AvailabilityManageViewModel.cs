using System.ComponentModel.DataAnnotations;
using VTS.Models;

namespace VTS.ViewModels.Veterinarians;

public class AvailabilityManageViewModel
{
    public int VeterinarianId { get; set; }
    public string VeterinarianName { get; set; } = string.Empty;
    public string ClinicName { get; set; } = string.Empty;
    public TimeOnly ClinicOpeningTime { get; set; }
    public TimeOnly ClinicClosingTime { get; set; }

    public List<VeterinarianAvailability> Availabilities { get; set; } = new();

    [Required(ErrorMessage = "Gün seçimi zorunludur.")]
    [Display(Name = "Gün")]
    public DayOfWeek DayOfWeek { get; set; } = DayOfWeek.Monday;

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [Display(Name = "Başlangıç Saati")]
    public TimeOnly StartTime { get; set; } = new(9, 0);

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [Display(Name = "Bitiş Saati")]
    public TimeOnly EndTime { get; set; } = new(17, 0);
}
