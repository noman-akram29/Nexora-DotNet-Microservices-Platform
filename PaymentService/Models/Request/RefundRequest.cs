using System.ComponentModel.DataAnnotations;

namespace PaymentService.Models.Request;

public class RefundRequest
{
    [Range(typeof(decimal), "0.01", "79228162514264337593543950335",
        ErrorMessage = "RefundAmount must be greater than zero.")]
    public decimal RefundAmount { get; set; }

    public string? Note { get; set; }
}
