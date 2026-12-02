using System.ComponentModel.DataAnnotations.Schema;

namespace OrderService.Models
{
    public class OrderItem
    {
        public Guid Id { get; set; }

        public Guid OrderId { get; set; }
        public Guid ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }

       /// <summary>Sale price at the time of order (final, does not change according to Product.Price)</summary>
        public decimal UnitPrice { get; set; }

        /// <summary>
        /// Purchase price (cost price) at the time of ordering.
        /// Locked from Product.CostPrice when creating the order — serves accurate profit reporting.
        /// </summary>
        public decimal UnitCost { get; set; }

        [NotMapped]
        public decimal TotalPrice => Quantity * UnitPrice;

        [NotMapped]
        public decimal TotalCost => Quantity * UnitCost;

        /// <summary>Gross profit of this product line in the order.</summary>
        [NotMapped]
        public decimal Profit => TotalPrice - TotalCost;

        public Order? Order { get; set; }
    }
}

