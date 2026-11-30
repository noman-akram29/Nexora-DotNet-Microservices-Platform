using CommonService.Annotations;
using Microsoft.AspNetCore.Mvc;
using PaymentService.Models.Request;
using PaymentService.Services.Interface;
using PaymentService.Utils.Enum;
using CommonService.Filters;

namespace PaymentService.Controllers;

[ApiController]
[Route("api/v1/payments")]
public class PaymentController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    /// <summary>Get the list of transactions with filter + pagination</summary>
    [HttpGet]
    [RequiresPermission("GET", "/api/v1/payments")]
    [ApiMessage("Transactions retrieved successfully.")]
    public async Task<IActionResult> GetAll([FromQuery] PaymentFilterRequest filter)
    {
        var result = await _paymentService.GetPagedPaymentsAsync(filter);
        return Ok(result);
    }

    /// <summary>Get the details of a transaction by ID</summary>
    [HttpGet("{id:guid}")]
    [RequiresPermission("GET", "/api/v1/payments/{id}")]
    [ApiMessage("Transaction details retrieved successfully.")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _paymentService.GetPaymentByIdAsync(id);
        return Ok(result);
    }

    /// <summary>Get the latest transaction of an order</summary>
    [HttpGet("by-order/{orderId:guid}")]
    [RequiresPermission("GET", "/api/v1/payments/by-order/{orderId}")]
    [ApiMessage("Order transaction retrieved successfully.")]
    public async Task<IActionResult> GetByOrderId(Guid orderId)
    {
        var result = await _paymentService.GetLatestByOrderIdAsync(orderId);
        return Ok(result);
    }

    /// <summary>Admin confirms manual payment (COD / BankTransfer)</summary>
    [HttpPut("{id:guid}/confirm")]
    [RequiresPermission("PUT", "/api/v1/payments/{id}/confirm")]
    [ApiMessage("Payment confirmed successfully.")]
    public async Task<IActionResult> ConfirmManualPayment(Guid id)
    {
        var result = await _paymentService.ConfirmManualPaymentAsync(id);
        return Ok(result);
    }

    /// <summary>Admin refunds the transaction</summary>
    [HttpPost("{id:guid}/refund")]
    [RequiresPermission("POST", "/api/v1/payments/{id}/refund")]
    [ApiMessage("Refund processed successfully.")]
    public async Task<IActionResult> Refund(Guid id, [FromBody] RefundRequest request)
    {
        var result = await _paymentService.RefundAsync(id, request.RefundAmount, request.Note);
        return Ok(result);
    }
}
