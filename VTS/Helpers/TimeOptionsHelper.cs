using Microsoft.AspNetCore.Mvc.Rendering;

namespace VTS.Helpers;

public static class TimeOptionsHelper
{
    public static List<SelectListItem> Get24HourOptions(TimeOnly? selected = null, int stepMinutes = 30)
    {
        var times = new SortedSet<TimeOnly>();
        for (var totalMinutes = 0; totalMinutes < 24 * 60; totalMinutes += stepMinutes)
        {
            times.Add(new TimeOnly(totalMinutes / 60, totalMinutes % 60));
        }

        if (selected.HasValue)
        {
            times.Add(new TimeOnly(selected.Value.Hour, selected.Value.Minute));
        }

        var selectedStr = selected?.ToString("HH:mm");
        return times
            .Select(t =>
            {
                var label = t.ToString("HH:mm");
                return new SelectListItem
                {
                    Value = label,
                    Text = label,
                    Selected = label == selectedStr
                };
            })
            .ToList();
    }
}
