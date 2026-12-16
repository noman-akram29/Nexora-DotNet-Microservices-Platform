
using CommonService.Events;
using CommonService.Exceptions;
using CommonService.Specifications;
using MassTransit;
using Moq;
using PaymentService.Models;
using PaymentService.Repository.Interface;
using PaymentService.Services;
using PaymentService.Utils.Enum;
using Xunit;

namespace Nexora.UnitTests;

public sealed class PaymentWorkflowRegressionTests
{
    private readonly Mock<IPaymentRepository> _repository = new();
    private readonly Mock<IPublishEndpoint> _publisher = new();
    private readonly PaymentServiceImpl _service;

    public PaymentWorkflowRegressionTests()
    {
        _service = new PaymentServiceImpl(
            _repository.Object,
            _publisher.Object);

        _repository
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void GivenTransaction(PaymentTransaction? transaction)
    {
        _repository
            .Setup(x => x.GetEntityWithSpec(
                It.IsAny<ISpecification<PaymentTransaction>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(transaction);
    }

    [Fact]
    public async Task ConfirmManualPayment_AlreadySuccessful_RejectsDuplicateConfirmation()
    {
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            OrderId = Guid.NewGuid(),
            Method = PaymentMethod.COD,
            Status = PaymentStatus.Success,
            Amount = 100m,
            PaidAt = DateTime.UtcNow.AddMinutes(-5)
        };

        GivenTransaction(transaction);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.ConfirmManualPaymentAsync(transaction.Id));

        _repository.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);

        _publisher.Verify(
            x => x.Publish(
                It.IsAny<PaymentSucceededEvent>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ConfirmManualPayment_MissingTransaction_ThrowsNotFound()
    {
        GivenTransaction(null);

        await Assert.ThrowsAsync<NotFoundException>(
            () => _service.ConfirmManualPaymentAsync(Guid.NewGuid()));

        _repository.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);

        _publisher.Verify(
            x => x.Publish(
                It.IsAny<PaymentSucceededEvent>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ConfirmManualPayment_EventPublishFails_DoesNotSaveTransaction()
    {
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            OrderId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            Method = PaymentMethod.COD,
            Status = PaymentStatus.Pending,
            Amount = 100m
        };

        GivenTransaction(transaction);

        _publisher
            .Setup(x => x.Publish(
                It.IsAny<PaymentSucceededEvent>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Broker unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ConfirmManualPaymentAsync(transaction.Id));

        _repository.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RefundAsync_PendingTransaction_RejectsRefund()
    {
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            Method = PaymentMethod.COD,
            Status = PaymentStatus.Pending,
            Amount = 100m
        };

        GivenTransaction(transaction);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.RefundAsync(transaction.Id, 25m, "Invalid refund"));

        Assert.Equal(0m, transaction.RefundedAmount);

        _repository.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RefundAsync_ExceedsRemainingBalance_RejectsRefund()
    {
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            Method = PaymentMethod.BankTransfer,
            Status = PaymentStatus.Success,
            Amount = 100m,
            RefundedAmount = 80m
        };

        GivenTransaction(transaction);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.RefundAsync(transaction.Id, 25m, "Excess refund"));

        Assert.Equal(80m, transaction.RefundedAmount);

        _repository.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
