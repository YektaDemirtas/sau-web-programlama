using System.ComponentModel.DataAnnotations;

namespace VTS.Models;

public class Clinic
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(150)]
    [Display(Name = "Klinik Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(300)]
    [Display(Name = "Adres")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon numarası zorunludur.")]
    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(25)]
    [Display(Name = "Telefon")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Açılış saati zorunludur.")]
    [Display(Name = "Açılış Saati")]
    public TimeOnly OpeningTime { get; set; } = new(9, 0);

    [Required(ErrorMessage = "Kapanış saati zorunludur.")]
    [Display(Name = "Kapanış Saati")]
    public TimeOnly ClosingTime { get; set; } = new(18, 0);

    [Required(ErrorMessage = "Çalışma günleri zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Çalışma Günleri")]
    public string WorkingDays { get; set; } = "Pazartesi - Cumartesi";

    public ICollection<VetService> Services { get; set; } = new List<VetService>();

    public ICollection<Veterinarian> Veterinarians { get; set; } = new List<Veterinarian>();
}
