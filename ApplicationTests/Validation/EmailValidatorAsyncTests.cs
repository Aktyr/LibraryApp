namespace LibApp.ApplicationTests.Validation;

[TestFixture]
public class EmailValidatorAsyncTests
{
    [Test]
    public async Task ValidateAsync_WithValidEmail_ReturnsIsValid()
    {
        // Arrange
        var validator = new EmailValidatorAsync();
        var email = "user@example.com";

        // Act
        var result = await validator.ValidateAsync(email);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Errors, Is.Empty);
            Assert.That(result.PolicyErrors, Is.Empty);
        });
    }

    [Test]
    public async Task ValidateAsync_WithEmptyEmail_ReturnsError()
    {
        // Arrange
        var validator = new EmailValidatorAsync();
        var email = "";

        // Act
        var result = await validator.ValidateAsync(email);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.PolicyErrors.Select(e => e.Code), Has.Member(PolicyErrorCode.EmailRequired));
        });
    }

    [Test]
    public async Task ValidateAsync_WithInvalidEmail_ReturnsError()
    {
        // Arrange
        var validator = new EmailValidatorAsync();
        var email = "not-an-email";

        // Act
        var result = await validator.ValidateAsync(email);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.PolicyErrors.Select(e => e.Code), Has.Member(PolicyErrorCode.EmailInvalid));
        });
    }

    [Test]
    public async Task ValidateAsync_WithEmailWithoutAtSymbol_ReturnsError()
    {
        // Arrange
        var validator = new EmailValidatorAsync();
        var email = "userexample.com";

        // Act
        var result = await validator.ValidateAsync(email);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.PolicyErrors.Select(e => e.Code), Has.Member(PolicyErrorCode.EmailInvalid));
        });
    }

    [Test]
    public async Task ValidateAsync_WithEmailWithoutDomain_ReturnsError()
    {
        // Arrange
        var validator = new EmailValidatorAsync();
        var email = "user@";

        // Act
        var result = await validator.ValidateAsync(email);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.PolicyErrors.Select(e => e.Code), Has.Member(PolicyErrorCode.EmailInvalid));
        });
    }
}
