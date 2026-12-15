using CommonService.Events;
using MassTransit;
using Microsoft.Extensions.Logging;
using Moq;
using NotificationService.Consumers;
using NotificationService.Services.Interface;
using Xunit;

namespace Nexora.UnitTests;

public sealed class OtpRequestedConsumerTests
{
    [Fact]
    public async Task Consume_ValidOtpEvent_DelegatesEmailDelivery()
    {
        var emailService = new Mock<IEmailService>();
        var logger = Mock.Of<ILogger<OtpRequestedConsumer>>();
        var consumer = new OtpRequestedConsumer(emailService.Object, logger);
        var message = new OtpRequestedEvent
        {
            Email = "recipient@example.com",
            OtpCode = "482915",
            OtpType = "REGISTER"
        };
        var context = new Mock<ConsumeContext<OtpRequestedEvent>>();
        context.SetupGet(x => x.Message).Returns(message);

        await consumer.Consume(context.Object);

        emailService.Verify(
            x => x.SendOtpEmailAsync("recipient@example.com", "482915", "REGISTER"),
            Times.Once);
    }

    [Fact]
    public async Task Consume_EmailDeliveryFails_PropagatesExceptionForMassTransitRetry()
    {
        var emailService = new Mock<IEmailService>();
        var logger = Mock.Of<ILogger<OtpRequestedConsumer>>();
        var consumer = new OtpRequestedConsumer(emailService.Object, logger);
        var message = new OtpRequestedEvent
        {
            Email = "recipient@example.com",
            OtpCode = "482915",
            OtpType = "RESET_PASSWORD"
        };
        var context = new Mock<ConsumeContext<OtpRequestedEvent>>();
        context.SetupGet(x => x.Message).Returns(message);
        emailService.Setup(x => x.SendOtpEmailAsync(
                message.Email, message.OtpCode, message.OtpType))
            .ThrowsAsync(new InvalidOperationException("SMTP unavailable"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(context.Object));

        Assert.Equal("SMTP unavailable", exception.Message);
        emailService.Verify(
            x => x.SendOtpEmailAsync(message.Email, message.OtpCode, message.OtpType),
            Times.Once);
    }
}
