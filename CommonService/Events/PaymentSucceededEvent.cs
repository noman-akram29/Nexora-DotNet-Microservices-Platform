using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CommonService.Events
{
    public class PaymentSucceededEvent
    {
        public Guid OrderId { get; set; }
        public Guid? CustomerId { get; set; }         // ← so CustomerService knows whose debt to delete
        public decimal Amount { get; set; }           // ← so that CustomerService knows how many to delete
        public string PaymentMethod { get; set; } = string.Empty; // ← Only if it's 'COD' is there a debt that needs to be cleared
        public string TransactionId { get; set; } = string.Empty;
        public DateTime ProcessedAt { get; set; }
    }
}
