using System.Threading.Channels;
using AuthLab.Common.Data;
using AuthLab.Common.Entities;
using AuthLab.Features.Auth;
using AuthLab.Features.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace AuthLab.Test.UnitTest.AuthenticationTests;

public class OnboardTest
{
    private readonly OnboardService _onboardService;
    private readonly AppDbContext _dbContext;

    public OnboardTest()
    {
        // In-memory database
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _dbContext = new AppDbContext(dbOptions);

        // Mocks
        var hybridCache = Substitute.For<HybridCache>();
        var passwordHasher = Substitute.For<IPasswordHasher<User>>();
        passwordHasher.HashPassword(Arg.Any<User>(), Arg.Any<string>()).Returns("hashed-password");

        // Real CryptographyService with a fake 64-char key
        var piiOptions = Options.Create(
            new PiiSecurityOptions { HashingKey = new string('a', 64) }
        );
        var cryptographyService = new CryptographyService(piiOptions);

        // EnqueOtpEmailService with an unbounded channel
        var channel = Channel.CreateUnbounded<EmailOtpRequest>();
        var enqueOtpEmail = new EnqueOtpEmailService(channel);

        var logger = Substitute.For<ILogger<OnboardService>>();

        _onboardService = new OnboardService(
            hybridCache,
            cryptographyService,
            passwordHasher,
            _dbContext,
            enqueOtpEmail,
            logger
        );
    }

    [Fact]
    public async Task TestUserRegistration_ValidRequest_ReturnsSuccess()
    {
        // Arrange
        var request = new RegisterRequest(
            Email: "test@example.com",
            FirstName: "John",
            Password: "Password1!",
            ConfirmPassword: "Password1!"
        );

        // Act
        var result = await _onboardService.RegisterUserAsync(request, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.Equal(
            (ReadOnlySpan<char>)
                "Registration successful, check your email for the confirmation code",
            result.Data.Message
        );
        Assert.NotEqual(Guid.Empty, result.Data.OtpId);
    }

    [Fact]
    public async Task TestUserRegistration_InvalidEmail_ReturnsValidationError()
    {
        // Arrange
        var request = new RegisterRequest(
            Email: "not-an-email",
            FirstName: "John",
            Password: "Password1!",
            ConfirmPassword: null
        );

        // Act
        var result = await _onboardService.RegisterUserAsync(request, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(422, result.Error.StatusCode);
    }

    [Fact]
    public async Task TestUserRegistration_WeakPassword_ReturnsValidationError()
    {
        // Arrange
        var request = new RegisterRequest(
            Email: "test@example.com",
            FirstName: "John",
            Password: "weak",
            ConfirmPassword: null
        );

        // Act
        var result = await _onboardService.RegisterUserAsync(request, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(422, result.Error.StatusCode);
    }

    [Fact]
    public async Task TestUserRegistration_MismatchedPasswords_ReturnsValidationError()
    {
        // Arrange
        var request = new RegisterRequest(
            Email: "test@example.com",
            FirstName: "John",
            Password: "Password1!",
            ConfirmPassword: "Different1!"
        );

        // Act
        var result = await _onboardService.RegisterUserAsync(request, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(422, result.Error.StatusCode);
    }

    [Fact]
    public async Task TestUserRegistration_DuplicateEmail_ReturnsBadRequest()
    {
        // Arrange — seed an existing user
        var existingUser = User.Create("duplicate@example.com", "john");
        _dbContext.Users.Add(existingUser);
        await _dbContext.SaveChangesAsync();

        var request = new RegisterRequest(
            Email: "duplicate@example.com",
            FirstName: "John",
            Password: "Password1!",
            ConfirmPassword: null
        );

        // Act
        var result = await _onboardService.RegisterUserAsync(request, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(400, result.Error.StatusCode);
    }

    [Fact]
    public async Task TestUserRegistration_PersistsUserToDatabase_And_Email_Not_Confirmed()
    {
        // Arrange
        var request = new RegisterRequest(
            Email: "persisted@example.com",
            FirstName: "John",
            Password: "Password1!",
            ConfirmPassword: null
        );

        // Act
        await _onboardService.RegisterUserAsync(request, CancellationToken.None);
        var user = await _dbContext.Users.FirstOrDefaultAsync(u =>
            u.Email == "persisted@example.com"
        );

        // Assert
        Assert.NotNull(user);
        Assert.False(user.EmailConfirmed);
    }
}
