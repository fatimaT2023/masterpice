namespace MasterpieceMVC.Models.ViewModels;

// What the home page pricing cards show. Read from the Plans table and the commission setting,
// so a change made in the admin pages shows up here too.
public class HomePricingViewModel
{
    public List<PlanCard> Plans { get; set; } = new();
    public decimal CommissionRate { get; set; } = 10m;

    public class PlanCard
    {
        public string Name { get; set; } = string.Empty;
        public decimal MonthlyPrice { get; set; }
        public int MaxChildren { get; set; }
        public int DailyActivities { get; set; }
    }
}
