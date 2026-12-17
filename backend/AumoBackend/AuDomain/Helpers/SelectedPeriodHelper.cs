using AumoBackend.AuDomain.Models;

namespace AumoBackend.AuDomain.Helpers;

public static class PeriodSelectionRules
{
    public static void ApplySelection(IEnumerable<Period> userPeriods, int selectedPeriodId)
    {
        foreach (var period in userPeriods)
        {
            period.IsSelected = period.Id == selectedPeriodId;
        }
    }

    public static void ClearSelection(IEnumerable<Period> userPeriods)
    {
        foreach (var period in userPeriods)
        {
            period.IsSelected = false;
        }
    }
}