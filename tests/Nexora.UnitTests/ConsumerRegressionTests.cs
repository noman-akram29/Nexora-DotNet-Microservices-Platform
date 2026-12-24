
using CommonService.Events;
using CustomerService.Consumers;
using CustomerService.Models;
using CustomerService.Repository.Interface;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Nexora.UnitTests;
using OrderService.Consumers;
using OrderService.Services.Interfaces;
using OrderService.Utils.Enums;
using PaymentService.Consumers;
using PaymentService.Data;
using ProductService.Consumers;
using ProductService.Data;
using ReportService.Consumers;
using ReportService.Data;
using Xunit;

namespace Nexora.UnitTests;

public sealed class ConsumerRegressionTests
{
    // ---------------------------------------------------------
    // PAYMENT: OrderCreatedConsumer
    // ---------------------------------------------------------

    [Fact]
    public async Task PaymentConsumer_EmptyOrderId_ThrowsAndDoesNotPersist()
    {
        await using var db = CreatePaymentDb();
        var consumer = new PaymentService.Consumers.OrderCreatedConsumer(db);

        var message = new OrderCreatedEvent
        {
            OrderId = Guid.Empty,
            TotalAmount = 32m,
            PaymentMethod = "COD"
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Contains("empty OrderId", exception.Message);
        Assert.Empty(await db.PaymentTransactions.ToListAsync());
    }

    [Fact]
    public async Task PaymentConsumer_NegativeAmount_ThrowsAndDoesNotPersist()
    {
        await using var db = CreatePaymentDb();
        var consumer = new PaymentService.Consumers.OrderCreatedConsumer(db);

        var message = new OrderCreatedEvent
        {
            OrderId = Guid.NewGuid(),
            TotalAmount = -1m,
            PaymentMethod = "COD"
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Contains("negative payment amount", exception.Message);
        Assert.Empty(await db.PaymentTransactions.ToListAsync());
    }

    [Fact]
    public async Task PaymentConsumer_InvalidPaymentMethod_ThrowsAndDoesNotPersist()
    {
        await using var db = CreatePaymentDb();
        var consumer = new PaymentService.Consumers.OrderCreatedConsumer(db);

        var message = new OrderCreatedEvent
        {
            OrderId = Guid.NewGuid(),
            TotalAmount = 32m,
            PaymentMethod = "INVALID_METHOD"
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Contains("Invalid payment method", exception.Message);
        Assert.Empty(await db.PaymentTransactions.ToListAsync());
    }

    // ---------------------------------------------------------
    // PRODUCT: OrderStatusChangedConsumer
    // ---------------------------------------------------------

    [Fact]
    public async Task ProductConsumer_EmptyOrderId_Throws()
    {
        await using var db = CreateProductDb();

        var consumer = new ProductService.Consumers.OrderStatusChangedConsumer(
            db,
            Mock.Of<ILogger<ProductService.Consumers.OrderStatusChangedConsumer>>(),
            Mock.Of<IPublishEndpoint>());

        var message = new OrderStatusChangedEvent
        {
            OrderId = Guid.Empty,
            OldStatus = "New",
            NewStatus = "Processing",
            Items = new List<OrderItemInfo>
            {
                new() { ProductId = Guid.NewGuid(), Quantity = 1 }
            }
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Contains("empty OrderId", exception.Message);
    }

    [Fact]
    public async Task ProductConsumer_EmptyItems_Throws()
    {
        await using var db = CreateProductDb();

        var consumer = new ProductService.Consumers.OrderStatusChangedConsumer(
            db,
            Mock.Of<ILogger<ProductService.Consumers.OrderStatusChangedConsumer>>(),
            Mock.Of<IPublishEndpoint>());

        var message = new OrderStatusChangedEvent
        {
            OrderId = Guid.NewGuid(),
            OldStatus = "New",
            NewStatus = "Processing",
            Items = new List<OrderItemInfo>()
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Contains("no inventory items", exception.Message);
    }

    [Fact]
    public async Task ProductConsumer_InvalidQuantity_ThrowsBeforeDatabaseTransaction()
    {
        await using var db = CreateProductDb();

        var consumer = new ProductService.Consumers.OrderStatusChangedConsumer(
            db,
            Mock.Of<ILogger<ProductService.Consumers.OrderStatusChangedConsumer>>(),
            Mock.Of<IPublishEndpoint>());

        var message = new OrderStatusChangedEvent
        {
            OrderId = Guid.NewGuid(),
            OldStatus = "New",
            NewStatus = "Processing",
            Items = new List<OrderItemInfo>
            {
                new() { ProductId = Guid.NewGuid(), Quantity = 0 }
            }
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Contains("invalid inventory quantities", exception.Message);
    }

    // ---------------------------------------------------------
    // REPORT: OrderCompletedConsumer
    // ---------------------------------------------------------

    [Fact]
    public async Task ReportConsumer_EmptyOrderId_Throws()
    {
        await using var db = CreateReportDb();

        var consumer = new OrderCompletedConsumer(
            db,
            Mock.Of<ILogger<OrderCompletedConsumer>>());

        var message = new OrderCompletedEvent
        {
            OrderId = Guid.Empty,
            CompletedAt = DateTime.UtcNow,
            Items = new List<OrderItemInfo>
            {
                new() { Quantity = 1, UnitPrice = 32m, UnitCost = 18m }
            }
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Contains("empty OrderId", exception.Message);
    }

    [Fact]
    public async Task ReportConsumer_EmptyItems_Throws()
    {
        await using var db = CreateReportDb();

        var consumer = new OrderCompletedConsumer(
            db,
            Mock.Of<ILogger<OrderCompletedConsumer>>());

        var message = new OrderCompletedEvent
        {
            OrderId = Guid.NewGuid(),
            CompletedAt = DateTime.UtcNow,
            Items = new List<OrderItemInfo>()
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Contains("has no items", exception.Message);
    }

    [Theory]
    [InlineData(0, 32, 18)]
    [InlineData(1, -1, 18)]
    [InlineData(1, 32, -1)]
    public async Task ReportConsumer_InvalidItemValues_Throws(
        int quantity,
        decimal unitPrice,
        decimal unitCost)
    {
        await using var db = CreateReportDb();

        var consumer = new OrderCompletedConsumer(
            db,
            Mock.Of<ILogger<OrderCompletedConsumer>>());

        var message = new OrderCompletedEvent
        {
            OrderId = Guid.NewGuid(),
            CompletedAt = DateTime.UtcNow,
            Items = new List<OrderItemInfo>
            {
                new()
                {
                    Quantity = quantity,
                    UnitPrice = unitPrice,
                    UnitCost = unitCost
                }
            }
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Contains("invalid item values", exception.Message);
    }

    // ---------------------------------------------------------
    // REPORT: ProductStockChangedConsumer
    // ---------------------------------------------------------

    [Fact]
    public async Task StockReportConsumer_EmptyProductId_Throws()
    {
        await using var db = CreateReportDb();

        var consumer = new ProductStockChangedConsumer(db);

        var message = new ProductStockChangedEvent
        {
            ProductId = Guid.Empty,
            ProductName = "Regression Product",
            SKU = "REG-001",
            ProcessedAt = DateTime.UtcNow
        };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));
    }

    [Fact]
    public async Task StockReportConsumer_MissingProcessedAt_Throws()
    {
        await using var db = CreateReportDb();

        var consumer = new ProductStockChangedConsumer(db);

        var message = new ProductStockChangedEvent
        {
            ProductId = Guid.NewGuid(),
            ProductName = "Regression Product",
            SKU = "REG-002",
            ProcessedAt = default
        };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));
    }

    // ---------------------------------------------------------
    // CUSTOMER: UserRegisteredConsumer
    // ---------------------------------------------------------

    [Fact]
    public async Task UserRegisteredConsumer_NewUser_CreatesMatchingCustomerProfile()
    {
        var repository = new Mock<ICustomerRepository>();
        var logger = Mock.Of<ILogger<UserRegisteredConsumer>>();

        var userId = Guid.NewGuid();
        var registeredAt = DateTime.UtcNow;

        repository.Setup(x => x.GetByIdAsync(userId))
            .ReturnsAsync((Customer?)null);

        repository.Setup(x => x.GetByEmailAsync("regression@example.com"))
            .ReturnsAsync((Customer?)null);

        Customer? addedCustomer = null;

        repository.Setup(x => x.AddAsync(
                It.IsAny<Customer>(),
                It.IsAny<CancellationToken>()))
            .Callback<Customer, CancellationToken>((customer, _) =>
                addedCustomer = customer)
            .Returns(Task.CompletedTask);

        repository.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var consumer = new UserRegisteredConsumer(repository.Object, logger);

        var message = new UserRegisteredEvent
        {
            UserId = userId,
            Username = "Regression User",
            Email = "regression@example.com",
            RegisteredAt = registeredAt
        };

        await consumer.Consume(CreateContext(message));

        Assert.NotNull(addedCustomer);
        Assert.Equal(userId, addedCustomer.Id);
        Assert.Equal("Regression User", addedCustomer.FullName);
        Assert.Equal("regression@example.com", addedCustomer.Email);
        Assert.Equal(registeredAt, addedCustomer.CreatedAt);

        repository.Verify(
            x => x.AddAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()),
            Times.Once);

        repository.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UserRegisteredConsumer_ExistingUserId_DoesNotCreateDuplicate()
    {
        var repository = new Mock<ICustomerRepository>();

        var userId = Guid.NewGuid();

        repository.Setup(x => x.GetByIdAsync(userId))
            .ReturnsAsync(new Customer
            {
                Id = userId,
                Email = "existing@example.com"
            });

        var consumer = new UserRegisteredConsumer(
            repository.Object,
            Mock.Of<ILogger<UserRegisteredConsumer>>());

        var message = new UserRegisteredEvent
        {
            UserId = userId,
            Username = "Existing User",
            Email = "existing@example.com",
            RegisteredAt = DateTime.UtcNow
        };

        await consumer.Consume(CreateContext(message));

        repository.Verify(
            x => x.AddAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()),
            Times.Never);

        repository.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task UserRegisteredConsumer_EmailBelongsToAnotherUser_ThrowsConflict()
    {
        var repository = new Mock<ICustomerRepository>();

        var requestedUserId = Guid.NewGuid();
        var existingUserId = Guid.NewGuid();

        repository.Setup(x => x.GetByIdAsync(requestedUserId))
            .ReturnsAsync((Customer?)null);

        repository.Setup(x => x.GetByEmailAsync("claimed@example.com"))
            .ReturnsAsync(new Customer
            {
                Id = existingUserId,
                Email = "claimed@example.com"
            });

        var consumer = new UserRegisteredConsumer(
            repository.Object,
            Mock.Of<ILogger<UserRegisteredConsumer>>());

        var message = new UserRegisteredEvent
        {
            UserId = requestedUserId,
            Username = "Conflicting User",
            Email = "claimed@example.com",
            RegisteredAt = DateTime.UtcNow
        };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        repository.Verify(
            x => x.AddAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()),
            Times.Never);

        repository.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ---------------------------------------------------------
    // ORDER: PaymentSucceededConsumer
    // ---------------------------------------------------------

    [Fact]
    public async Task PaymentSucceededConsumer_ValidEvent_RequestsProcessingTransition()
    {
        var orderService = new Mock<IOrderService>();

        var orderId = Guid.NewGuid();

        orderService.Setup(x => x.UpdateOrderStatusIfNewAsync(
                orderId,
                OrderStatus.Processing))
            .Returns(Task.CompletedTask);

        var consumer = new OrderPaymentSucceededConsumer(
            orderService.Object,
            Mock.Of<ILogger<OrderPaymentSucceededConsumer>>());

        var message = new PaymentSucceededEvent
        {
            OrderId = orderId,
            Amount = 32m
        };

        await consumer.Consume(CreateContext(message));

        orderService.Verify(
            x => x.UpdateOrderStatusIfNewAsync(
                orderId,
                OrderStatus.Processing),
            Times.Once);
    }

    [Fact]
    public async Task PaymentSucceededConsumer_OrderServiceFails_PropagatesException()
    {
        var orderService = new Mock<IOrderService>();

        var orderId = Guid.NewGuid();

        orderService.Setup(x => x.UpdateOrderStatusIfNewAsync(
                orderId,
                OrderStatus.Processing))
            .ThrowsAsync(new InvalidOperationException("Order update failed"));

        var consumer = new OrderPaymentSucceededConsumer(
            orderService.Object,
            Mock.Of<ILogger<OrderPaymentSucceededConsumer>>());

        var message = new PaymentSucceededEvent
        {
            OrderId = orderId,
            Amount = 32m
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(CreateContext(message)));

        Assert.Equal("Order update failed", exception.Message);
    }

    // ---------------------------------------------------------
    // TEST HELPERS
    // ---------------------------------------------------------

    private static PaymentDbContext CreatePaymentDb()
    {
        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new PaymentDbContext(options);
    }

    private static ProductDbContext CreateProductDb()
    {
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new ProductDbContext(options);
    }

    private static ReportDbContext CreateReportDb()
    {
        var options = new DbContextOptionsBuilder<ReportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new ReportDbContext(options);
    }

    private static ConsumeContext<T> CreateContext<T>(T message)
        where T : class
    {
        var context = new Mock<ConsumeContext<T>>();
        context.SetupGet(x => x.Message).Returns(message);
        return context.Object;
    }
}
