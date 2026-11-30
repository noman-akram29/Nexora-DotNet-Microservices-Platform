using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CommonService.Events
{
    public class OrderStatusChangedEvent
    {
        public Guid OrderId { get; set; }
        public Guid? CustomerId { get; set; }         // ← so CustomerService knows who to update
        public string OldStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }      // ← for CustomerService to add/subtract TotalSpent
        public string PaymentMethod { get; set; } = string.Empty; // ← to know if it's COD
        public List<OrderItemInfo> Items { get; set; } = new List<OrderItemInfo>();
        public DateTime ProcessedAt { get; set; }
    }
}
