namespace LibApp.ApplicationTests.Validation;

[TestFixture]
public class PenaltyPaymentPolicyTests
{
    [Test]
    public void Validate_WhenPenaltyIsNull_ReturnsError()
    {
        // Act
        var errors = PenaltyPaymentPolicy.Validate(
            penalty: null,
            returnDate: DateTime.UtcNow.AddDays(-1),
            hasExistingPayment: false);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(errors, Has.Count.EqualTo(1));
            Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.PenaltyPaymentNoPenalty));
        });
    }

    [Test]
    public void Validate_WhenPenaltyIsZero_ReturnsError()
    {
        // Act
        var errors = PenaltyPaymentPolicy.Validate(
            penalty: 0m,
            returnDate: DateTime.UtcNow.AddDays(-1),
            hasExistingPayment: false);

        // Assert
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.PenaltyPaymentNoPenalty));
    }

    [Test]
    public void Validate_WhenBookNotReturned_ReturnsError()
    {
        // Act
        var errors = PenaltyPaymentPolicy.Validate(
            penalty: 100m,
            returnDate: null,
            hasExistingPayment: false);

        // Assert
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.PenaltyPaymentBookNotReturned));
    }

    [Test]
    public void Validate_WhenAlreadyPaid_ReturnsError()
    {
        // Act
        var errors = PenaltyPaymentPolicy.Validate(
            penalty: 100m,
            returnDate: DateTime.UtcNow.AddDays(-1),
            hasExistingPayment: true);

        // Assert
        Assert.That(errors.Select(e => e.Code), Has.Member(PolicyErrorCode.PenaltyPaymentAlreadyPaid));
    }

    [Test]
    public void Validate_WithValidData_ReturnsEmptyList()
    {
        // Act
        var errors = PenaltyPaymentPolicy.Validate(
            penalty: 100m,
            returnDate: DateTime.UtcNow.AddDays(-1),
            hasExistingPayment: false);

        // Assert
        Assert.That(errors, Is.Empty);
    }
}
