using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VTS.ViewModels.Pets;

public class PetFormViewModel
{
    public int Id { get; set; }

    [Display(Name = "Hayvan Sahibi")]
    public string? OwnerId { get; set; }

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
    public DateOnly BirthDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddYears(-1));

    [Required(ErrorMessage = "Kilo bilgisi zorunludur.")]
    [Range(0.05, 200, ErrorMessage = "Kilo 0,05 ile 200 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal WeightKg { get; set; } = 3.0m;

    [StringLength(500)]
    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    [Display(Name = "Fotoğraf (Opsiyonel)")]
    public IFormFile? PhotoFile { get; set; }

    public string? ExistingPhotoUrl { get; set; }

    [Display(Name = "Mevcut fotoğrafı kaldır")]
    public bool RemovePhoto { get; set; }

    public SelectList? Owners { get; set; }
}
