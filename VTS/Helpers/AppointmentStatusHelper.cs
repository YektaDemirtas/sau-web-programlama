using VTS.Models;

namespace VTS.Helpers;

public static class AppointmentStatusHelper
{
    public static string ToTurkishName(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Bekliyor",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Rejected => "Reddedildi",
        AppointmentStatus.Completed => "Tamamlandı",
        AppointmentStatus.Cancelled => "İptal Edildi",
        _ => status.ToString()
    };

    public static string ToBadgeClass(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "text-bg-warning",
        AppointmentStatus.Approved => "text-bg-primary",
        AppointmentStatus.Rejected => "text-bg-danger",
        AppointmentStatus.Completed => "text-bg-success",
        AppointmentStatus.Cancelled => "text-bg-secondary",
        _ => "text-bg-light"
    };
}
