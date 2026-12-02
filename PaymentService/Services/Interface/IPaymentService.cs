using CommonService.Common;
using PaymentService.Models.Request;
using PaymentService.Models.Response;
using PaymentService.Utils.Enum;

namespace PaymentService.Services.Interface;

public interface IPaymentService
{
    /// <summary>Get the list of transactions with filter + pagination</summary>
    Task<ResultPaginationDto<PaymentTransactionResponse>> GetPagedPaymentsAsync(PaymentFilterRequest filter);

    /// <summary>Get transaction details by ID</summary>
    Task<PaymentTransactionResponse> GetPaymentByIdAsync(Guid id);

    /// <summary>Get the latest transaction of an order</summary>
    Task<PaymentTransactionResponse?> GetLatestByOrderIdAsync(Guid orderId);

    /// <summary>Admin confirms manual payment (COD / BankTransfer)</summary>
    Task<PaymentTransactionResponse> ConfirmManualPaymentAsync(Guid transactionId);

    /// <summary>Admin refunds 1 transaction</summary>
    Task<PaymentTransactionResponse> RefundAsync(Guid transactionId, decimal refundAmount, string? note);
}
