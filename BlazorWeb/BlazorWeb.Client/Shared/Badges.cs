using LibApp.Core.Enums;
using Microsoft.AspNetCore.Components.Rendering;

namespace BlazorWeb.Client.Shared;

/// <summary>
/// Бейджи роли пользователя и статуса подписки — единое представление
/// для Users, UserProfile и MyProfile. Тексты, цвета и разметка в одном месте.
/// </summary>
public static class Badges
{
    public static RenderFragment Role(UserRole role) => b => RenderBadge(b, RoleStyle(role));
    public static RenderFragment Status(SubscriptionStatus status) => b => RenderBadge(b, StatusStyle(status));

    public static string RoleName(UserRole role) => EnumLabels.For(role);

    public static string StatusName(SubscriptionStatus status) => EnumLabels.For(status);

    public static string PaymentStatusName(PenaltyPaymentStatus status) => EnumLabels.For(status);

    /// <summary>Бейдж для булева флага (например, просрочка / нет просрочки).</summary>
    public static RenderFragment Overdue(bool hasOverdue, string yesText, string noText) => b =>
    {
        var (bg, fg) = hasOverdue ? ("#fde7e9", "#a30000") : ("#e6f7eb", "#0a7f2e");
        b.OpenElement(0, "span");
        b.AddAttribute(1, "style", $"background:{bg};color:{fg};padding:2px 10px;border-radius:10px;font-size:12px;");
        b.AddContent(2, hasOverdue ? yesText : noText);
        b.CloseElement();
    };

    public static RenderFragment PaymentStatus(PenaltyPaymentStatus status, DateTime? paidAt = null) => b =>
    {
        b.OpenElement(0, "span");
        b.AddAttribute(1, "style", $"background:{PaymentStyle(status).Bg};color:{PaymentStyle(status).Fg};padding:2px 10px;border-radius:10px;font-size:12px;");
        b.AddContent(2, PaymentStatusName(status));
        b.CloseElement();
        if (status == PenaltyPaymentStatus.Paid && paidAt.HasValue)
        {
            b.OpenElement(3, "div");
            b.AddAttribute(4, "style", "font-size:11px;color:#666;");
            b.AddContent(5, paidAt.Value.ToLocalTime().ToString("dd.MM.yyyy"));
            b.CloseElement();
        }
    };

    private static (string Bg, string Fg, string Text) PaymentStyle(PenaltyPaymentStatus status) => status switch
    {
        PenaltyPaymentStatus.Paid => ("#e6f7eb", "#0a7f2e", PaymentStatusName(status)),
        _ => ("#fde7e9", "#a30000", PaymentStatusName(status))
    };

    private static (string Bg, string Fg, string Text) RoleStyle(UserRole role) => role switch
    {
        UserRole.Admin => ("#fde7e9", "#a30000", RoleName(role)),
        UserRole.Librarian => ("#e6f0fb", "#003a6b", RoleName(role)),
        _ => ("#f3f3f3", "#555", RoleName(role))
    };

    private static (string Bg, string Fg, string Text) StatusStyle(SubscriptionStatus status) => status switch
    {
        SubscriptionStatus.Active => ("#e6f7eb", "#0a7f2e", StatusName(status)),
        SubscriptionStatus.Frozen => ("#fde7e9", "#a30000", StatusName(status)),
        _ => ("#fff3d9", "#8a4b00", StatusName(status))
    };

    private static void RenderBadge(RenderTreeBuilder b, (string Bg, string Fg, string Text) s)
    {
        b.OpenElement(0, "span");
        b.AddAttribute(1, "style",
            $"background:{s.Bg};color:{s.Fg};padding:2px 10px;border-radius:10px;font-size:12px;");
        b.AddContent(2, s.Text);
        b.CloseElement();
    }
}