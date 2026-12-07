using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace VTS.Models;

public class Pet
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Hayvan Sahibi")]
    public string OwnerId { get; set; } = string.Empty;

    public ApplicationUser? Owner { get; set; }

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Ad")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür alanı zorunludur.")]
    [StringLength(60)]
    [Display(Name = "Tür")]
    public string Species { get; set; } = string.Empty;

    [Required(ErrorMessage = "Irk alanı zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Irk")]
    public string Breed { get; set; } = string.Empty;

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly BirthDate { get; set; }

    [Required(ErrorMessage = "Kilo bilgisi zorunludur.")]
    [Range(0.05, 200, ErrorMessage = "Kilo 0,05 ile 200 kg arasında olmalıdır.")]
    [Precision(5, 2)]
    [Display(Name = "Kilo (kg)")]
    public decimal WeightKg { get; set; }

    [StringLength(300)]
    [Display(Name = "Fotoğraf")]
    public string? PhotoUrl { get; set; }

    [StringLength(500)]
    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    public ICollection<VaccinationRecord> Vaccinations { get; set; } = new List<VaccinationRecord>();

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
