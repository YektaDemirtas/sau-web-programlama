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
        AppointmentStatus.Pending => "vts-badge-pending",
        AppointmentStatus.Approved => "vts-badge-approved",
        AppointmentStatus.Rejected => "vts-badge-rejected",
        AppointmentStatus.Completed => "vts-badge-completed",
        AppointmentStatus.Cancelled => "vts-badge-cancelled",
        _ => "text-bg-light"
    };
}
