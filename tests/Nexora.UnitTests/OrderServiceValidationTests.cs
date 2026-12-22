using CommonService.Exceptions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Moq;
using OrderService.Data;
using OrderService.Models;
using OrderService.Models.Request;
using OrderService.Repository.Interfaces;
using OrderService.Services;
using OrderService.Utils.Enums;
using Xunit;

namespace Nexora.UnitTests;

public sealed class OrderServiceValidationTests : IDisposable
{
    private readonly Mock<IOrderRepository> _orders = new();
    private readonly Mock<IPublishEndpoint> _publisher = new();
    private readonly Mock<IHttpClientFactory> _httpClients = new();
    private readonly OrderDbContext _db;
    private readonly OrderServiceImpl _service;

    public OrderServiceValidationTests()
    {
        var options = new DbContextOptionsBuilder<OrderDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new OrderDbContext(options);
        _service = new OrderServiceImpl(_orders.Object, _publisher.Object, _db, _httpClients.Object);
    }

    private static CreateOrderRequest ValidRequest() => new()
    {
        CustomerName = "Test Customer",
        CustomerPhone = "03000000000",
        ShippingAddress = "Test Address",
        PaymentMethod = PaymentMethod.COD,
        ShippingFee = 100,
        Items = new List<OrderItemRequest>
        {
            new() { ProductId = Guid.NewGuid(), Quantity = 2 }
        }
    };

    [Fact]
    public async Task CreateOrderAsync_RejectsNullRequest()
    {
        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.CreateOrderAsync(null!, null));
        _httpClients.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrderAsync_RejectsEmptyItems()
    {
        var request = ValidRequest();
        request.Items.Clear();

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.CreateOrderAsync(request, null));
        _httpClients.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrderAsync_RejectsNegativeShippingFee()
    {
        var request = ValidRequest();
        request.ShippingFee = -0.01m;

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.CreateOrderAsync(request, null));
        _httpClients.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrderAsync_RejectsUndefinedPaymentMethod()
    {
        var request = ValidRequest();
        request.PaymentMethod = (PaymentMethod)999;

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.CreateOrderAsync(request, null));
        _httpClients.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrderAsync_RejectsEmptyCustomerIdentity()
    {
        var request = ValidRequest();

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.CreateOrderAsync(request, Guid.Empty));
        _httpClients.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrderAsync_RejectsInvalidProductId()
    {
        var request = ValidRequest();
        request.Items[0].ProductId = Guid.Empty;

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.CreateOrderAsync(request, null));
        _httpClients.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrderAsync_RejectsNonPositiveQuantity()
    {
        var request = ValidRequest();
        request.Items[0].Quantity = 0;

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.CreateOrderAsync(request, null));
        _httpClients.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrderAsync_RejectsDuplicateProductLines()
    {
        var request = ValidRequest();
        request.Items.Add(new OrderItemRequest
        {
            ProductId = request.Items[0].ProductId,
            Quantity = 1
        });

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.CreateOrderAsync(request, null));
        _httpClients.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void Order_ComputesSubtotalTotalAndProfitFromLineSnapshots()
    {
        var order = new Order
        {
            ShippingFee = 75,
            Items = new List<OrderItem>
            {
                new() { Quantity = 2, UnitPrice = 120, UnitCost = 70 },
                new() { Quantity = 1, UnitPrice = 80, UnitCost = 45 }
            }
        };

        Assert.Equal(320m, order.SubTotal);
        Assert.Equal(395m, order.TotalAmount);
        Assert.Equal(135m, order.Items.Sum(x => x.Profit));
        Assert.Equal(185m, order.Items.Sum(x => x.TotalCost));
    }

    public void Dispose() => _db.Dispose();
}
