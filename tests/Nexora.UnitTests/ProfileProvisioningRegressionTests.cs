using AuthService.Data;
using CommonService.Events;
using CustomerService.Consumers;
using CustomerService.Models;
using CustomerService.Repository.Interface;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Nexora.UnitTests;

public sealed class ProfileProvisioningRegressionTests
{
    [Fact]
    public async Task AuthBootstrapper_PublishesAdminProfileEvent_AndRepeatsSafelyOnRestart()
    {
        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        await using var db = new AuthDbContext(options);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["NEXORA_ADMIN_EMAIL"] = "admin@nexora.local",
                ["NEXORA_ADMIN_PASSWORD"] = "Test-Only-Admin-Password-123!"
            })
            .Build();
        var publisher = new Mock<IPublishEndpoint>();
        publisher.Setup(x => x.Publish(
                It.IsAny<UserRegisteredEvent>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await AuthBootstrapper.SeedAsync(db, configuration, publisher.Object);
        var seededAdmin = await db.Users.SingleAsync();

        await AuthBootstrapper.SeedAsync(db, configuration, publisher.Object);

        Assert.Equal("admin@nexora.local", seededAdmin.Email);
        Assert.NotEqual(Guid.Empty, seededAdmin.Id);
        Assert.Equal(1, await db.Users.CountAsync());
        publisher.Verify(x => x.Publish(
            It.Is<UserRegisteredEvent>(e =>
                e.UserId == seededAdmin.Id &&
                e.Email == seededAdmin.Email &&
                e.Username == seededAdmin.Username),
            It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task UserRegisteredConsumer_CreatesProfileWithAuthUserId()
    {
        var repository = new Mock<ICustomerRepository>();
        repository.Setup(x => x.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Customer?)null);
        repository.Setup(x => x.GetByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((Customer?)null);
        repository.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var consumer = new UserRegisteredConsumer(
            repository.Object,
            Mock.Of<ILogger<UserRegisteredConsumer>>());
        var message = new UserRegisteredEvent
        {
            UserId = Guid.NewGuid(),
            Username = "nexora-admin",
            Email = "admin@nexora.local",
            RegisteredAt = DateTime.UtcNow
        };
        var context = new Mock<ConsumeContext<UserRegisteredEvent>>();
        context.SetupGet(x => x.Message).Returns(message);

        await consumer.Consume(context.Object);

        repository.Verify(x => x.AddAsync(
            It.Is<Customer>(c =>
                c.Id == message.UserId &&
                c.FullName == message.Username &&
                c.Email == message.Email),
            It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UserRegisteredConsumer_DuplicateUserId_DoesNotCreateDuplicateProfile()
    {
        var existing = new Customer
        {
            Id = Guid.NewGuid(),
            Email = "admin@nexora.local"
        };
        var repository = new Mock<ICustomerRepository>();
        repository.Setup(x => x.GetByIdAsync(existing.Id)).ReturnsAsync(existing);
        var consumer = new UserRegisteredConsumer(
            repository.Object,
            Mock.Of<ILogger<UserRegisteredConsumer>>());
        var context = new Mock<ConsumeContext<UserRegisteredEvent>>();
        context.SetupGet(x => x.Message).Returns(new UserRegisteredEvent
        {
            UserId = existing.Id,
            Email = existing.Email,
            Username = "nexora-admin",
            RegisteredAt = DateTime.UtcNow
        });

        await consumer.Consume(context.Object);

        repository.Verify(x => x.AddAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()), Times.Never);
        repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UserRegisteredConsumer_EmailBelongsToDifferentUser_FaultsWithoutCreatingIncorrectLink()
    {
        var conflictingCustomer = new Customer
        {
            Id = Guid.NewGuid(),
            Email = "admin@nexora.local"
        };
        var repository = new Mock<ICustomerRepository>();
        repository.Setup(x => x.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Customer?)null);
        repository.Setup(x => x.GetByEmailAsync(conflictingCustomer.Email))
            .ReturnsAsync(conflictingCustomer);
        var consumer = new UserRegisteredConsumer(
            repository.Object,
            Mock.Of<ILogger<UserRegisteredConsumer>>());
        var context = new Mock<ConsumeContext<UserRegisteredEvent>>();
        context.SetupGet(x => x.Message).Returns(new UserRegisteredEvent
        {
            UserId = Guid.NewGuid(),
            Email = conflictingCustomer.Email,
            Username = "different-user",
            RegisteredAt = DateTime.UtcNow
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => consumer.Consume(context.Object));

        Assert.Contains("already linked", exception.Message);
        repository.Verify(x => x.AddAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()), Times.Never);
        repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
