namespace CustomerService.Utils.Enum;

public enum DebtTransactionType
{
    /// <summary>Customers making purchases with deferred payment (COD not yet collected) — creating new debt</summary>
    NewDebt = 0,

    /// <summary>Customer pays off debt — reduces outstanding balance</summary>
    Payment = 1,
}
