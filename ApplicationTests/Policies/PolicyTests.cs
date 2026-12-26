namespace LibApp.ApplicationTests.Policies;

[TestFixture]
public class UserPolicyTests
{
    [Test]
    public void ValidateNameAndContact_WithValidData_ReturnsEmpty()
    {
        var errors = UserPolicy.ValidateNameAndContact("Иванов", "Иван", "Иванович", "info@test.com");
        Assert.That(errors, Is.Empty);
    }

    [TestCase("", "First", "Middle", "info", PolicyErrorCode.UserLastNameRequired)]
    [TestCase("Last", "", "Middle", "info", PolicyErrorCode.UserFirstNameRequired)]
    [TestCase("Last", "First", "", "", PolicyErrorCode.UserContactRequired)]
    public void ValidateNameAndContact_WhenRequiredFieldEmpty_ReturnsCode(
        string lastName, string firstName, string middleName, string contactInfo, PolicyErrorCode expectedCode)
    {
        var errors = UserPolicy.ValidateNameAndContact(lastName, firstName, middleName, contactInfo);
        Assert.That(errors.Select(e => e.Code), Has.Member(expectedCode));
    }

    [Test]
    public void ValidateNameAndContact_WhenFieldsTooLong_ReturnsCodesWithLimitsAsArgs()
    {
        var errors = UserPolicy.ValidateNameAndContact(
            new string('A', UserPolicy.MaxNameLength + 1),
            new string('B', UserPolicy.MaxNameLength + 1),
            new string('C', UserPolicy.MaxNameLength + 1),
            new string('D', UserPolicy.MaxContactInfoLength + 1));

        Assert.Multiple(() =>
        {
            Assert.That(errors.Select(e => e.Code), Is.EqualTo(new[]
            {
                PolicyErrorCode.UserLastNameTooLong,
                PolicyErrorCode.UserFirstNameTooLong,
                PolicyErrorCode.UserMiddleNameTooLong,
                PolicyErrorCode.UserContactTooLong
            }));
            Assert.That(errors[0].Args, Is.EqualTo(new object?[] { UserPolicy.MaxNameLength }));
            Assert.That(errors[1].Args, Is.EqualTo(new object?[] { UserPolicy.MaxNameLength }));
            Assert.That(errors[2].Args, Is.EqualTo(new object?[] { UserPolicy.MaxNameLength }));
            Assert.That(errors[3].Args, Is.EqualTo(new object?[] { UserPolicy.MaxContactInfoLength }));
        });
    }
}

[TestFixture]
public class BookPolicyTests
{
    private static List<PolicyError> ValidateValidBook(
        string title = "Война и мир",
        string author = "Лев Толстой",
        int year = 1869,
        string publisher = "Русский вестник",
        string? genre = "Роман",
        string? description = "Описание",
        IReadOnlyCollection<string>? imageUrls = null)
        => BookPolicy.Validate(title, author, year, publisher, genre, description, imageUrls);

    [Test]
    public void Validate_WithValidData_ReturnsEmpty()
    {
        var errors = ValidateValidBook(imageUrls: ["https://example.com/cover.png"]);
        Assert.That(errors, Is.Empty);
    }

    [Test]
    public void Validate_WhenRequiredFieldsEmpty_ReturnsRequiredCodes()
    {
        var errors = BookPolicy.Validate("", "", 2000, " ", null, null, null);

        Assert.That(errors.Select(e => e.Code), Is.EqualTo(new[]
        {
            PolicyErrorCode.BookTitleRequired,
            PolicyErrorCode.BookAuthorRequired,
            PolicyErrorCode.BookPublisherRequired
        }));
    }

    [Test]
    public void Validate_WhenAllFieldsInvalid_ReturnsCodesInOrderAndArgs()
    {
        var errors = BookPolicy.Validate(
            new string('A', BookPolicy.MaxTitleLength + 1),
            new string('B', BookPolicy.MaxAuthorLength + 1),
            -1,
            " ",
            new string('C', BookPolicy.MaxGenreLength + 1),
            new string('D', BookPolicy.MaxDescriptionLength + 1),
            [new string('E', BookPolicy.MaxImageUrlLength + 1), "ftp://example.com/a.png"]);

        Assert.Multiple(() =>
        {
            Assert.That(errors.Select(e => e.Code), Is.EqualTo(new[]
            {
                PolicyErrorCode.BookTitleTooLong,
                PolicyErrorCode.BookAuthorTooLong,
                PolicyErrorCode.BookYearOutOfRange,
                PolicyErrorCode.BookPublisherRequired,
                PolicyErrorCode.BookGenreTooLong,
                PolicyErrorCode.BookDescriptionTooLong,
                PolicyErrorCode.BookImageUrlTooLong,
                PolicyErrorCode.BookImageUrlInvalid
            }));
            Assert.That(errors[0].Args, Is.EqualTo(new object?[] { BookPolicy.MaxTitleLength }));
            Assert.That(errors[1].Args, Is.EqualTo(new object?[] { BookPolicy.MaxAuthorLength }));
            Assert.That(errors[2].Args, Is.EqualTo(new object?[] { BookPolicy.MaxYear }));
            Assert.That(errors[4].Args, Is.EqualTo(new object?[] { BookPolicy.MaxGenreLength }));
            Assert.That(errors[5].Args, Is.EqualTo(new object?[] { BookPolicy.MaxDescriptionLength }));
            Assert.That(errors[6].Args, Is.EqualTo(new object?[] { BookPolicy.MaxImageUrlLength }));
        });
    }

    [Test]
    public void Validate_WhenYearNegative_ReturnsYearCode()
    {
        var errors = ValidateValidBook(year: -1);
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.BookYearOutOfRange));
    }

    [Test]
    public void Validate_WhenYearBeyondMaxFutureOffset_ReturnsYearCode()
    {
        var year = DateTime.UtcNow.Year + BookPolicy.MaxFutureYearOffset + 1;
        var errors = ValidateValidBook(year: year);
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.BookYearOutOfRange));
    }

    [Test]
    public void Validate_WhenYearAtUpperBoundary_ReturnsEmpty()
    {
        var errors = ValidateValidBook(year: BookPolicy.MaxYear);
        Assert.That(errors, Is.Empty);
    }
}

[TestFixture]
public class RoomPolicyTests
{
    [Test]
    public void Validate_WithValidName_ReturnsEmpty()
    {
        Assert.That(RoomPolicy.Validate("Читальный зал"), Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Validate_WhenNameEmpty_ReturnsRequiredCode(string name)
    {
        var errors = RoomPolicy.Validate(name);
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.RoomNameRequired));
    }

    [Test]
    public void Validate_WhenNameTooLong_ReturnsCodeWithLimitAsArg()
    {
        var errors = RoomPolicy.Validate(new string('A', RoomPolicy.MaxNameLength + 1));

        Assert.Multiple(() =>
        {
            Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.RoomNameTooLong));
            Assert.That(errors.Single().Args, Is.EqualTo(new object?[] { RoomPolicy.MaxNameLength }));
        });
    }
}

[TestFixture]
public class EmailPolicyTests
{
    [Test]
    public void Validate_WithValidEmail_ReturnsEmpty()
    {
        Assert.That(EmailPolicy.Validate("user@example.com"), Is.Empty);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Validate_WhenEmailEmpty_ReturnsRequiredCode(string? email)
    {
        var errors = EmailPolicy.Validate(email);
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.EmailRequired));
    }

    [Test]
    public void Validate_WhenEmailTooLong_ReturnsCodeWithLimitAsArg()
    {
        var email = new string('a', EmailPolicy.MaxLength) + "@example.com";
        var errors = EmailPolicy.Validate(email);

        Assert.Multiple(() =>
        {
            Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.EmailTooLong));
            Assert.That(errors.Single().Args, Is.EqualTo(new object?[] { EmailPolicy.MaxLength }));
        });
    }

    [TestCase("not-an-email")]
    [TestCase("user@")]
    [TestCase("userexample.com")]
    public void Validate_WhenEmailInvalid_ReturnsInvalidCode(string email)
    {
        var errors = EmailPolicy.Validate(email);
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.EmailInvalid));
    }
}

[TestFixture]
public class PasswordPolicyTests
{
    [Test]
    public void Validate_WithValidPassword_ReturnsEmpty()
    {
        Assert.That(PasswordPolicy.Validate("Password123!"), Is.Empty);
        Assert.That(PasswordPolicy.Validate("Пароль123!"), Is.Empty);
    }

    [TestCase("password123!", PolicyErrorCode.PasswordRequiresUpper)]
    [TestCase("PASSWORD123!", PolicyErrorCode.PasswordRequiresLower)]
    [TestCase("Password!", PolicyErrorCode.PasswordRequiresDigit)]
    [TestCase("Password123", PolicyErrorCode.PasswordRequiresNonAlphanumeric)]
    [TestCase("Pass1!", PolicyErrorCode.PasswordTooShort)]
    [TestCase("", PolicyErrorCode.PasswordRequired)]
    public void Validate_WeakPassword_ReturnsExpectedCode(string password, PolicyErrorCode expectedCode)
    {
        var errors = PasswordPolicy.Validate(password);
        Assert.That(errors.Select(e => e.Code), Has.Member(expectedCode));
    }

    [Test]
    public void Validate_TooShort_ReturnsMinLengthAsArg()
    {
        var errors = PasswordPolicy.Validate("Pass1!");

        Assert.Multiple(() =>
        {
            Assert.That(errors.Single().Code, Is.EqualTo(PolicyErrorCode.PasswordTooShort));
            Assert.That(errors.Single().Args, Is.EqualTo(new object?[] { PasswordPolicy.MinLength }));
        });
    }

    [Test]
    public void Validate_TooLong_ReturnsTooLongCode()
    {
        var errors = PasswordPolicy.Validate(new string('A', PasswordPolicy.MaxLength + 1) + "a1!");
        Assert.That(errors.Select(e => e.Code), Is.EqualTo(new[] { PolicyErrorCode.PasswordTooLong }));
    }
}

[TestFixture]
public class DiscardPolicyTests
{
    [Test]
    public void ValidateDiscard_WithValidData_ReturnsEmpty()
    {
        var errors = DiscardPolicy.ValidateDiscard(
            amount: 2,
            bookCount: 5,
            availableCount: 3,
            compensation: 150m,
            reason: DiscardReason.Loss,
            approvedBy: "Иванов И.И.");

        Assert.That(errors, Is.Empty);
    }

    [Test]
    public void ValidateDiscard_WhenAmountNotPositive_ReturnsCode()
    {
        var errors = DiscardPolicy.ValidateDiscard(0, 5, 5, null, DiscardReason.Wear);
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.DiscardAmountMustBePositive));
    }

    [Test]
    public void ValidateDiscard_WhenAmountExceedsBookCount_ReturnsCodeWithArgs()
    {
        var errors = DiscardPolicy.ValidateDiscard(10, 5, 5, null, DiscardReason.Wear);
        var error = errors.Single(e => e.Code == PolicyErrorCode.DiscardAmountExceedsTotal);

        Assert.That(error.Args, Is.EqualTo(new object?[] { 10, 5 }));
    }

    [Test]
    public void ValidateDiscard_WhenAmountExceedsAvailable_ReturnsCodeWithIssuedAndAvailableArgs()
    {
        var errors = DiscardPolicy.ValidateDiscard(2, 4, 1, null, DiscardReason.Wear);
        var error = errors.Single(e => e.Code == PolicyErrorCode.DiscardAmountExceedsAvailable);

        Assert.That(error.Args, Is.EqualTo(new object?[] { 2, 3, 1 }));
    }

    [TestCase(null)]
    [TestCase(0)]
    public void ValidateDiscard_WhenLossWithoutCompensation_ReturnsCode(decimal? compensation)
    {
        var errors = DiscardPolicy.ValidateDiscard(1, 5, 5, compensation, DiscardReason.Loss);
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.DiscardLossCompensationRequired));
    }

    [Test]
    public void ValidateDiscard_WhenCompensationNegative_ReturnsCode()
    {
        var errors = DiscardPolicy.ValidateDiscard(1, 5, 5, -10m, DiscardReason.Wear);
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.DiscardCompensationNegative));
    }

    [Test]
    public void ValidateDiscard_WhenApprovedByTooLong_ReturnsCodeWithLimitAsArg()
    {
        var errors = DiscardPolicy.ValidateDiscard(
            1, 5, 5, null, DiscardReason.Wear,
            new string('A', DiscardPolicy.MaxApprovedByNameLength + 1));
        var error = errors.Single(e => e.Code == PolicyErrorCode.DiscardApprovedByTooLong);

        Assert.That(error.Args, Is.EqualTo(new object?[] { DiscardPolicy.MaxApprovedByNameLength }));
    }
}

[TestFixture]
public class BorrowingPolicyTests
{
    [Test]
    public void ValidateBorrow_WhenDaysWithinRange_ReturnsEmpty()
    {
        Assert.That(BorrowingPolicy.ValidateBorrow(14, 1, 30), Is.Empty);
    }

    [TestCase(0)]
    [TestCase(31)]
    public void ValidateBorrow_WhenDaysOutOfRange_ReturnsCodeWithRangeArgs(int borrowDays)
    {
        var errors = BorrowingPolicy.ValidateBorrow(borrowDays, 1, 30);

        Assert.Multiple(() =>
        {
            Assert.That(errors.Single().Code, Is.EqualTo(PolicyErrorCode.BorrowingDaysOutOfRange));
            Assert.That(errors.Single().Args, Is.EqualTo(new object?[] { 1, 30 }));
        });
    }

    [TestCase(0)]
    [TestCase(-5)]
    public void ValidateExtend_WhenExtraDaysNotPositive_ReturnsCode(int extraDays)
    {
        var errors = BorrowingPolicy.ValidateExtend(0, extraDays, 14);
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.BorrowingExtraDaysMustBePositive));
    }

    [Test]
    public void ValidateExtend_WhenLimitExceeded_ReturnsCodeWithMaxCurrentAndAvailableArgs()
    {
        var errors = BorrowingPolicy.ValidateExtend(10, 7, 14);

        Assert.Multiple(() =>
        {
            Assert.That(errors.Single().Code, Is.EqualTo(PolicyErrorCode.BorrowingExtendLimitExceeded));
            Assert.That(errors.Single().Args, Is.EqualTo(new object?[] { 14, 10, 4 }));
        });
    }

    [Test]
    public void ValidateExtend_WhenExactlyAtLimit_ReturnsEmpty()
    {
        Assert.That(BorrowingPolicy.ValidateExtend(10, 4, 14), Is.Empty);
    }
}

[TestFixture]
public class RoomBookErrorsTests
{
    [Test]
    public void BookCountLessThanBorrowedAndReserved_ReturnsCodeWithArgs()
    {
        var roomBookId = Guid.NewGuid();
        var error = RoomBookErrors.BookCountLessThanBorrowedAndReserved(5, 7, 1, roomBookId);

        Assert.Multiple(() =>
        {
            Assert.That(error.Code, Is.EqualTo(PolicyErrorCode.RoomBookCountLessThanBorrowedAndReserved));
            Assert.That(error.Args, Is.EqualTo(new object?[] { 5, 7, 1, roomBookId }));
        });
    }
}
