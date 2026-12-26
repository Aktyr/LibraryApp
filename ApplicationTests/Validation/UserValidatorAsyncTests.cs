namespace LibApp.ApplicationTests.Validation;

[TestFixture]
public class UserValidatorAsyncTests
{
    private static UserValidatorAsync CreateValidator() => new();

    private static IEnumerable<PolicyErrorCode> ErrorCodes(ValidationResponse response)
        => response.PolicyErrors.Select(e => e.Code);

    #region ValidateEmailAsync

    [Test]
    public async Task ValidateEmailAsync_WithValidEmail_ReturnsValid()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateEmailAsync("test@test.com");
        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public async Task ValidateEmailAsync_WithInvalidEmail_ReturnsError()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateEmailAsync("invalid-email");
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.EmailInvalid));
        });
    }

    [Test]
    public async Task ValidateEmailAsync_WithEmptyEmail_ReturnsError()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateEmailAsync("");
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.EmailRequired));
        });
    }

    #endregion

    #region ValidatePasswordAsync

    [Test]
    public async Task ValidatePasswordAsync_WithValidPassword_ReturnsValid()
    {
        var validator = CreateValidator();
        var result = await validator.ValidatePasswordAsync("Password123!");
        Assert.That(result.IsValid, Is.True);
    }

    [TestCase("password123!", PolicyErrorCode.PasswordRequiresUpper)]
    [TestCase("PASSWORD123!", PolicyErrorCode.PasswordRequiresLower)]
    [TestCase("Password!", PolicyErrorCode.PasswordRequiresDigit)]
    [TestCase("Password123", PolicyErrorCode.PasswordRequiresNonAlphanumeric)]
    [TestCase("Pass1!", PolicyErrorCode.PasswordTooShort)]
    [TestCase("", PolicyErrorCode.PasswordRequired)]
    public async Task ValidatePasswordAsync_WeakPassword_ReturnsExpectedError(string password, PolicyErrorCode expectedCode)
    {
        var validator = CreateValidator();
        var result = await validator.ValidatePasswordAsync(password);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(expectedCode));
        });
    }

    [Test]
    public async Task ValidatePasswordAsync_WithTooLongPassword_ReturnsError()
    {
        var validator = CreateValidator();
        var password = new string('A', 101);
        var result = await validator.ValidatePasswordAsync(password);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.PasswordTooLong));
        });
    }

    [TestCase("Пароль123!")]
    [TestCase("ПАроль123!")]
    [TestCase("ПарольPassword123!")]
    public async Task ValidatePasswordAsync_WithCyrillicLetters_ReturnsValid(string password)
    {
        var validator = CreateValidator();
        var result = await validator.ValidatePasswordAsync(password);
        Assert.That(result.IsValid, Is.True,
            $"Пароль '{password}' должен быть валиден. Ошибки: {string.Join("; ", result.Errors)}");
    }

    [TestCase("ПАРОЛЬ123!")]
    public async Task ValidatePasswordAsync_WithOnlyCyrillicUppercase_ReturnsLowercaseError(string password)
    {
        var validator = CreateValidator();
        var result = await validator.ValidatePasswordAsync(password);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.PasswordRequiresLower));
        });
    }

    [TestCase("пароль123!")]
    public async Task ValidatePasswordAsync_WithOnlyCyrillicLowercase_ReturnsUppercaseError(string password)
    {
        var validator = CreateValidator();
        var result = await validator.ValidatePasswordAsync(password);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.PasswordRequiresUpper));
        });
    }

    #endregion

    #region ValidateNameAndContactAsync

    [Test]
    public async Task ValidateNameAndContactAsync_WithValidData_ReturnsValid()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateNameAndContactAsync("Иванов", "Иван", "Иванович", "info@test.com");
        Assert.That(result.IsValid, Is.True);
    }

    [TestCase("", "First", "Middle", "info", PolicyErrorCode.UserLastNameRequired)]
    [TestCase("Last", "", "Middle", "info", PolicyErrorCode.UserFirstNameRequired)]
    [TestCase("Last", "First", "", "", PolicyErrorCode.UserContactRequired)]
    public async Task ValidateNameAndContactAsync_WithEmptyRequiredFields_ReturnsError(
        string lastName, string firstName, string middleName, string contactInfo, PolicyErrorCode expectedCode)
    {
        var validator = CreateValidator();
        var result = await validator.ValidateNameAndContactAsync(lastName, firstName, middleName, contactInfo);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(expectedCode));
        });
    }

    [Test]
    public async Task ValidateNameAndContactAsync_WhenLastNameTooLong_ReturnsError()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateNameAndContactAsync(new string('A', 101), "First", "Middle", "info");
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.UserLastNameTooLong));
        });
    }

    [Test]
    public async Task ValidateNameAndContactAsync_WhenFirstNameTooLong_ReturnsError()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateNameAndContactAsync("Last", new string('B', 101), "Middle", "info");
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.UserFirstNameTooLong));
        });
    }

    [Test]
    public async Task ValidateNameAndContactAsync_WhenMiddleNameTooLong_ReturnsError()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateNameAndContactAsync("Last", "First", new string('C', 101), "info");
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.UserMiddleNameTooLong));
        });
    }

    [Test]
    public async Task ValidateNameAndContactAsync_WhenContactInfoTooLong_ReturnsError()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateNameAndContactAsync("Last", "First", "Middle", new string('D', 201));
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.UserContactTooLong));
        });
    }

    [Test]
    public async Task ValidateNameAndContactAsync_WhenNamesExactlyMaxLength_ReturnsValid()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateNameAndContactAsync(
            new string('A', 100),
            new string('B', 100),
            new string('C', 100),
            "info@test.com"
        );
        Assert.That(result.IsValid, Is.True);
    }

    #endregion

    #region ValidateAllAsync

    [Test]
    public async Task ValidateAllAsync_WithValidData_ReturnsValid()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateAllAsync("test@test.com", "Password123!", "Иванов", "Иван", "Иванович", "info");
        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public async Task ValidateAllAsync_WithMultipleErrors_ReturnsAllErrors()
    {
        var validator = CreateValidator();
        var result = await validator.ValidateAllAsync("invalid", "123", "", "First", "Middle", "");
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Has.Count.GreaterThanOrEqualTo(3));
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.EmailInvalid));
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.PasswordTooShort));
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.UserLastNameRequired));
        });
    }

    #endregion
}
