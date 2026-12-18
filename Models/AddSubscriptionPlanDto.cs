namespace SWWebAPI.Models
{
    public class AddSubscriptionPlanDto
    {
        public required string plan_name { get; set; }
        public required int created_by { get; set; }
        public DateTime created_date { get; set; } = DateTime.Now;
        public int? modified_by { get; set; }

        public DateTime? modified_date { get; set; }

        public bool active { get; set; } = true;

    }
    public class GetSubscriberSubscriptionPlanDto
    {
        public string OrderNo { get; set; }
        public string PlanName { get; set; }
        public DateTime StartDate { get; set; }
        public string SubscriptionStatus { get; set; }
        public DateTime ExpiryDate { get; set; }
        public Decimal Price { get; set; }
        public string PriceSymbol { get; set; }
    }
}
