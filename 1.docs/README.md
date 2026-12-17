# Documentation index and current implementation notes

This folder contains service, data, and operational guides for the Nexora .NET microservices platform. The repository-level [README](../README.md) remains the overview and Docker quick-start; this page records the current order/payment implementation and points to the related guides.

The implementation notes below were checked against commit `6f7fa5875e0aab9dd7a4b86a4fd969cd752d96e8` and the current frontend order page.

## Current customer order flow

1. A signed-in customer opens **My Orders** at `/orders`, chooses **Create order**, selects available products and quantities, confirms phone/address and payment method, then submits.
2. The frontend sends `POST /api/v1/orders`. Product IDs and quantities are sent as order lines; OrderService checks the customer profile and obtains each product's current name, price, status, and stock from ProductService. Client-supplied prices are not authoritative.
3. OrderService saves a `New` order and publishes `OrderCreatedEvent`. Its EF Core bus outbox stores the event with the OrderService database work.
4. PaymentService creates a `Pending` payment. ProductService records `SaleOut` inventory transactions, updates stock, and publishes stock snapshots. ProductService serializes inventory work per order and uses the order reference in its ledger to make redelivery safe.
5. On cancellation, `OrderStatusChangedEvent` allows ProductService to create a matching `ReturnIn` only for stock previously deducted for that order. Repeated deliveries do not create duplicate movements.
6. Manual confirmation is available for `COD` and `BankTransfer` through `PUT /api/v1/payments/{id}/confirm`. A successful payment event advances an order from `New` to `Processing`; it does not move an order backward if staff already advanced it.
7. Admins can transition orders through `New → Processing → Shipping → Completed`, with cancellation permitted from `New`, `Processing`, or `Shipping`. Completing an order publishes `OrderCompletedEvent`; ReportService records the order once and updates daily, monthly, and yearly revenue/cost aggregates. CustomerService tracks completed spend and cancellation reversals using an order-level ledger.

Payment method enum values are `COD=0`, `BankTransfer=1`, `VNPay=2`, and `Momo=3`. The current manual-confirmation endpoint supports only COD and BankTransfer.

## Messaging reliability

AuthService, OrderService, PaymentService, and ProductService configure the MassTransit EF Core bus outbox with PostgreSQL. Their published events are persisted locally before the bus outbox dispatches them. Consumer-side processing also uses database transactions and order-level locking/idempotency where needed, particularly for payment creation, inventory movements, customer spend, and report aggregation.

## End-to-end lifecycle verification

The dynamic regression script at [tests/Invoke-Nexora-OrderLifecycle-E2E.ps1](../tests/Invoke-Nexora-OrderLifecycle-E2E.ps1) exercises registration/profile provisioning, order creation, inventory deduction and restoration, completion reporting, and COD payment confirmation. It reads administrator credentials from the repository `.env` file and requires a running local stack with Mailpit and a product with sufficient stock; it creates new test data and retains created order IDs.

From the repository root, run:

```powershell
.\tests\Invoke-Nexora-OrderLifecycle-E2E.ps1
```

An optional product GUID can be supplied with `-ProductId`; `-Quantity` controls the quantity in each of the two test orders. The companion [tests/Verify-Nexora-OrderLifecycle-E2E.ps1](../tests/Verify-Nexora-OrderLifecycle-E2E.ps1) checks persisted evidence for supplied cancelled/completed order IDs and a product ID.

## Guides

- [Current order and payment event flow](04.Flow_Detail_Guide.md)
- [Database analysis](02.Database_Analysis.md)
- [MassTransit outbox table notes](masstransit-outbox-tables.md)
- [Testing guide](Testing_Guide.md)

Some older implementation and step-by-step guides are retained as historical learning material. Their sample code and setup plans may not match the current implementation; use the current code and the flow guide above as the source of truth.
