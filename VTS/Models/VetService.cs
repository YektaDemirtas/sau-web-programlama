using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace VTS.Models;

public class VetService
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Klinik")]
    public int ClinicId { get; set; }

    public Clinic? Clinic { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(120)]
    [Display(Name = "Hizmet Adı")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Süre zorunludur.")]
    [Range(10, 480, ErrorMessage = "Hizmet süresi 10 ile 480 dakika arasında olmalıdır.")]
    [Display(Name = "Süre (Dakika)")]
    public int DurationMinutes { get; set; } = 30;

    [Required(ErrorMessage = "Ücret zorunludur.")]
    [Range(0, 100000, ErrorMessage = "Ücret 0 ile 100.000 arasında olmalıdır.")]
    [Precision(10, 2)]
    [Display(Name = "Ücret (TL)")]
    public decimal Price { get; set; }

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;

    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
