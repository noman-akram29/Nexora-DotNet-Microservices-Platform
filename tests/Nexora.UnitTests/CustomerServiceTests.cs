using AggregatorService.Models.Request;
using System.ComponentModel.DataAnnotations;
using CommonService.Exceptions;
using CommonService.Interfaces;
using CommonService.Specifications;
using CustomerService.Models;
using CustomerService.Models.Request;
using CustomerService.Repository.Interface;
using CustomerService.Services;
using CustomerService.Utils.Enum;
using Moq;
using Xunit;

namespace Nexora.UnitTests;

public sealed class CustomerServiceTests
{
    private readonly Mock<ICustomerRepository> _repository = new();
    private readonly Mock<IMediaService> _media = new();
    private readonly CustomerServiceImpl _service;

    public CustomerServiceTests()
    {
        _service = new CustomerServiceImpl(_repository.Object, _media.Object);
        _repository.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void GivenCustomer(Customer customer)
    {
        _repository.Setup(x => x.GetEntityWithSpec(
                It.IsAny<ISpecification<Customer>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(customer);
    }

    [Fact]
    public async Task CreateCustomerAsync_ValidRequest_CreatesActiveCustomer()
    {
        var request = new CreateCustomerRequest
        {
            FullName = "Test Customer",
            Phone = "+923001234567",
            Email = "customer@example.com",
            Address = "Rawalpindi"
        };

        var result = await _service.CreateCustomerAsync(request);

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal("Test Customer", result.FullName);
        Assert.Equal("+923001234567", result.Phone);
        Assert.Equal("customer@example.com", result.Email);
        Assert.Equal("Rawalpindi", result.Address);
        Assert.Equal(nameof(CustomerStatus.Active), result.Status);
        Assert.Null(result.AvatarUrl);
        Assert.Equal(0m, result.TotalSpent);
        Assert.Equal(0m, result.DebtAmount);
        _repository.Verify(x => x.PhoneExistsAsync(request.Phone), Times.Once);
        _repository.Verify(x => x.EmailExistsAsync(request.Email), Times.Once);
        _repository.Verify(x => x.AddAsync(
            It.Is<Customer>(c => c.FullName == request.FullName && c.Status == CustomerStatus.Active),
            It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _media.Verify(x => x.CommitFileAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CreateCustomerAsync_DuplicatePhone_RejectsBeforePersistence()
    {
        var request = new CreateCustomerRequest { FullName = "Customer", Phone = "03001234567" };
        _repository.Setup(x => x.PhoneExistsAsync(request.Phone, null)).ReturnsAsync(true);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.CreateCustomerAsync(request));

        _repository.Verify(x => x.AddAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(x => x.EmailExistsAsync(It.IsAny<string>(), null), Times.Never);
    }

    [Fact]
    public async Task CreateCustomerAsync_DuplicateNonEmptyEmail_RejectsBeforePersistence()
    {
        var request = new CreateCustomerRequest
        {
            FullName = "Customer",
            Phone = "03001234567",
            Email = "taken@example.com"
        };
        _repository.Setup(x => x.PhoneExistsAsync(request.Phone, null)).ReturnsAsync(false);
        _repository.Setup(x => x.EmailExistsAsync(request.Email, null)).ReturnsAsync(true);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.CreateCustomerAsync(request));

        _repository.Verify(x => x.AddAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateCustomerAsync_WithAvatar_CommitsAvatarToCustomersFolder()
    {
        var request = new CreateCustomerRequest
        {
            FullName = "Customer",
            Phone = "03001234567",
            AvatarUrl = "https://media.example/temp/avatar.png"
        };
        _repository.Setup(x => x.PhoneExistsAsync(request.Phone, null)).ReturnsAsync(false);
        _media.Setup(x => x.CommitFileAsync(request.AvatarUrl, "customers"))
            .ReturnsAsync("https://media.example/customers/avatar.png");

        var result = await _service.CreateCustomerAsync(request);

        Assert.Equal("https://media.example/customers/avatar.png", result.AvatarUrl);
        _media.Verify(x => x.CommitFileAsync(request.AvatarUrl, "customers"), Times.Once);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateCustomerAsync_ValidRequest_UpdatesFieldsAndPersists()
    {
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            FullName = "Old Name",
            Phone = "03001111111",
            Email = "old@example.com",
            Address = "Old address"
        };
        GivenCustomer(customer);
        var request = new UpdateCustomerRequest
        {
            FullName = "New Name",
            Phone = "03002222222",
            Email = "new@example.com",
            Address = "New address"
        };
        _repository.Setup(x => x.PhoneExistsAsync(request.Phone, customer.Id)).ReturnsAsync(false);
        _repository.Setup(x => x.EmailExistsAsync(request.Email, customer.Id)).ReturnsAsync(false);

        var result = await _service.UpdateCustomerAsync(customer.Id, request);

        Assert.Equal("New Name", customer.FullName);
        Assert.Equal("03002222222", customer.Phone);
        Assert.Equal("new@example.com", customer.Email);
        Assert.Equal("New address", customer.Address);
        Assert.NotNull(customer.UpdatedAt);
        Assert.Equal(customer.Id, result.Id);
        _repository.Verify(x => x.Update(customer), Times.Once);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateCustomerAsync_DuplicatePhoneOnAnotherCustomer_RejectsUpdate()
    {
        var customer = new Customer { Id = Guid.NewGuid(), Phone = "03001111111" };
        GivenCustomer(customer);
        var request = new UpdateCustomerRequest
        {
            FullName = "Customer",
            Phone = "03002222222"
        };
        _repository.Setup(x => x.PhoneExistsAsync(request.Phone, customer.Id)).ReturnsAsync(true);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.UpdateCustomerAsync(customer.Id, request));

        Assert.Equal("03001111111", customer.Phone);
        _repository.Verify(x => x.Update(It.IsAny<Customer>()), Times.Never);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateCustomerAsync_EmptyEmail_PreservesExistingEmail()
    {
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            Phone = "03001111111",
            Email = "keep@example.com"
        };
        GivenCustomer(customer);
        var request = new UpdateCustomerRequest
        {
            FullName = "Customer",
            Phone = customer.Phone,
            Email = ""
        };

        var result = await _service.UpdateCustomerAsync(customer.Id, request);

        Assert.Equal("keep@example.com", customer.Email);
        Assert.Equal("keep@example.com", result.Email);
        _repository.Verify(x => x.EmailExistsAsync(It.IsAny<string>(), It.IsAny<Guid?>()), Times.Never);
    }

    [Fact]
    public async Task DeleteCustomerAsync_SoftDeletesCustomer()
    {
        var customer = new Customer { Id = Guid.NewGuid() };
        GivenCustomer(customer);

        await _service.DeleteCustomerAsync(customer.Id);

        Assert.True(customer.IsDeleted);
        Assert.NotNull(customer.UpdatedAt);
        _repository.Verify(x => x.Update(customer), Times.Once);
        _repository.Verify(x => x.Delete(It.IsAny<Customer>()), Times.Never);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ToggleBlockCustomerAsync_ValidStatusChange_UpdatesStatus()
    {
        var customer = new Customer { Id = Guid.NewGuid(), Status = CustomerStatus.Active };
        GivenCustomer(customer);

        await _service.ToggleBlockCustomerAsync(customer.Id, CustomerStatus.Blocked);

        Assert.Equal(CustomerStatus.Blocked, customer.Status);
        Assert.NotNull(customer.UpdatedAt);
        _repository.Verify(x => x.Update(customer), Times.Once);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ToggleBlockCustomerAsync_SameStatus_RejectsNoOp()
    {
        var customer = new Customer { Id = Guid.NewGuid(), Status = CustomerStatus.Active };
        GivenCustomer(customer);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.ToggleBlockCustomerAsync(customer.Id, CustomerStatus.Active));

        _repository.Verify(x => x.Update(It.IsAny<Customer>()), Times.Never);
        _repository.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetCustomerByIdAsync_MissingCustomer_ThrowsNotFound()
    {
        _repository.Setup(x => x.GetEntityWithSpec(
                It.IsAny<ISpecification<Customer>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((Customer?)null);
        var id = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetCustomerByIdAsync(id));
    }

    [Theory]
    [InlineData("03001234567")]
    [InlineData("+923001234567")]
    public void UpdateCustomerRequest_AcceptsPakistaniLocalAndInternationalPhoneFormats(string phone)
    {
        var request = new UpdateCustomerRequest
        {
            FullName = "Admin User",
            Phone = phone,
            Email = "admin@nexora.com",
            Address = ""
        };
        var validationResults = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true);

        Assert.True(isValid, string.Join("; ", validationResults.Select(result => result.ErrorMessage)));
    }

    [Fact]
    public void UpdateCustomerRequest_AllowsOmittedEmailForProfileUpdate()
    {
        var request = new UpdateCustomerRequest
        {
            FullName = "Admin User",
            Phone = "03001234567",
            Address = ""
        };
        var validationResults = new List<ValidationResult>();

        Assert.True(Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true),
            string.Join("; ", validationResults.Select(result => result.ErrorMessage)));
        Assert.Null(request.Email);
    }

    [Fact]
    public void UpdateCustomerRequest_RejectsMalformedProvidedEmail()
    {
        var request = new UpdateCustomerRequest
        {
            FullName = "Admin User",
            Phone = "03001234567",
            Email = "not-an-email",
            Address = ""
        };
        var validationResults = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true));
        Assert.Contains(validationResults, result => result.ErrorMessage == "Email address is invalid.");
    }

    [Theory]
    [InlineData("abc1234567")]
    [InlineData("+92-abc-123")]
    public void UpdateCustomerRequest_RejectsNonNumericPhoneContent(string phone)
    {
        var request = new UpdateCustomerRequest
        {
            FullName = "Admin User",
            Phone = phone,
            Email = "",
            Address = ""
        };
        var validationResults = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true));
    }

    [Theory]
    [InlineData("03001234567")]
    [InlineData("+923001234567")]
    public void UpdateProfileAggregatedRequest_AcceptsPakistaniPhoneFormats(string phone)
    {
        var request = new UpdateProfileAggregatedRequest
        {
            Email = "admin@nexora.com",
            FullName = "Admin User",
            Phone = phone,
            Address = ""
        };
        var validationResults = new List<ValidationResult>();

        Assert.True(Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true),
            string.Join("; ", validationResults.Select(result => result.ErrorMessage)));
    }
}
