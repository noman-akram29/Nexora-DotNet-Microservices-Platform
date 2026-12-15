using CommonService.Exceptions;
using CommonService.Events;
using MassTransit;
using Moq;
using PaymentService.Models;
using PaymentService.Repository.Interface;
using PaymentService.Services;
using PaymentService.Utils.Enum;
using CommonService.Specifications;
using Xunit;

namespace Nexora.UnitTests;

public sealed class PaymentServiceTests
{
    private readonly Mock<IPaymentRepository> _repository = new();
    private readonly Mock<IPublishEndpoint> _publisher = new();
    private readonly PaymentServiceImpl _service;

    public PaymentServiceTests()
    {
        _service = new PaymentServiceImpl(_repository.Object, _publisher.Object);
        _repository.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void GivenTransaction(PaymentTransaction transaction)
    {
        _repository.Setup(x => x.GetEntityWithSpec(
                It.IsAny<ISpecification<PaymentTransaction>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(transaction);
    }

    [Theory]
    [InlineData(PaymentMethod.COD)]
    [InlineData(PaymentMethod.BankTransfer)]
    public async Task ConfirmManualPayment_PendingManualTransaction_MarksSuccessAndPublishesEvent(PaymentMethod method)
    {
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            OrderId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            Method = method,
            Status = PaymentStatus.Pending,
            Amount = 125.50m
        };
        GivenTransaction(transaction);
        _publisher.Setup(x => x.Publish(
                It.IsAny<PaymentSucceededEvent>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _service.ConfirmManualPaymentAsync(transaction.Id);

        Assert.Equal(nameof(PaymentStatus.Success), result.Status);
        Assert.NotNull(transaction.PaidAt);
        _repository.Verify(x => x.Update(transaction), Times.Once);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _publisher.Verify(x => x.Publish(
            It.Is<PaymentSucceededEvent>(e =>
                e.OrderId == transaction.OrderId &&
                e.Amount == transaction.Amount &&
                e.PaymentMethod == method.ToString()),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmManualPayment_OnlineGatewayMethod_RejectsManualConfirmation()
    {
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            Method = PaymentMethod.VNPay,
            Status = PaymentStatus.Pending,
            Amount = 100m
        };
        GivenTransaction(transaction);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.ConfirmManualPaymentAsync(transaction.Id));

        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _publisher.Verify(x => x.Publish(
            It.IsAny<PaymentSucceededEvent>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RefundAsync_PartialRefund_RetainsSuccessfulStatus()
    {
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            Method = PaymentMethod.BankTransfer,
            Status = PaymentStatus.Success,
            Amount = 100m,
            RefundedAmount = 20m
        };
        GivenTransaction(transaction);

        var result = await _service.RefundAsync(transaction.Id, 30m, "Partial refund");

        Assert.Equal(50m, transaction.RefundedAmount);
        Assert.Equal(nameof(PaymentStatus.Success), result.Status);
        Assert.Equal("Partial refund", transaction.FailureReason);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RefundAsync_FullRefund_ChangesStatusToRefunded()
    {
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            Method = PaymentMethod.COD,
            Status = PaymentStatus.Success,
            Amount = 100m,
            RefundedAmount = 25m
        };
        GivenTransaction(transaction);

        var result = await _service.RefundAsync(transaction.Id, 75m, null);

        Assert.Equal(100m, transaction.RefundedAmount);
        Assert.Equal(nameof(PaymentStatus.Refunded), result.Status);
        Assert.NotNull(transaction.RefundedAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task RefundAsync_InvalidAmount_RejectsRefund(decimal amount)
    {
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            Status = PaymentStatus.Success,
            Amount = 100m
        };
        GivenTransaction(transaction);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.RefundAsync(transaction.Id, amount, null));

        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
