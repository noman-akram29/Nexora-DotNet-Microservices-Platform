namespace PaymentService.Utils.Enum;

public enum PaymentStatus
{
    Pending   = 0,
    Success   = 1,  // synonym of Succeeded
    Failed    = 2,
    Refunded  = 3,
    Cancelled = 4,
}