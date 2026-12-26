using System.Globalization;

namespace LibApp.ApplicationTests.Policies;

[TestFixture]
public class PolicyErrorFormatterTests
{
    [Test]
    public void Format_EveryPolicyErrorCode_HasResourceAndFormatsWithMaxArgs()
    {
        foreach (var code in Enum.GetValues<PolicyErrorCode>())
        {
            var text = PolicyErrorFormatter.Format(new PolicyError(code, 1, 2, 3, 4));
            Assert.That(text, Is.Not.Null.And.Not.Empty, $"Нет текста для кода {code}");
        }
    }

    [Test]
    public void Format_WithArgs_SubstitutesValuesInOrder()
    {
        var text = PolicyErrorFormatter.Format(
            new PolicyError(PolicyErrorCode.DiscardAmountExceedsAvailable, 7, 3, 2));

        Assert.That(text, Is.EqualTo("Нельзя списать 7 экз. Выдано: 3, доступно: 2"));
    }

    [Test]
    public void Format_WithExplicitCulture_ReturnsNeutralText()
    {
        var text = PolicyErrorFormatter.Format(
            new PolicyError(PolicyErrorCode.RoomBookCountLessThanBorrowedAndReserved, 5, 7, 0, Guid.Empty),
            CultureInfo.InvariantCulture);

        Assert.That(text, Is.EqualTo(
            $"Нельзя установить общее количество (5) меньше суммы выданных (7) и забронированных (0) для RoomBook Id {Guid.Empty}"));
    }

    [Test]
    public void FormatAll_PreservesOrder()
    {
        var errors = new PolicyError[]
        {
            new(PolicyErrorCode.EmailRequired),
            new(PolicyErrorCode.PasswordRequired)
        };

        var formatted = PolicyErrorFormatter.FormatAll(errors);

        Assert.That(formatted, Is.EqualTo(new[] { "Email обязателен", "Пароль обязателен" }));
    }
}
