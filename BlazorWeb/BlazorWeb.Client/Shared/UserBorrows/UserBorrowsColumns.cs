using BlazorWeb.Client.Resources;
using LibApp.Core.Resources;
using BlazorWeb.Components.Shared.DataGrid;
using LibApp.Core.DTO.Borrowing;
using Microsoft.Extensions.Localization;

namespace BlazorWeb.Client.Shared.UserBorrows;

/// <summary>
/// Фабрики колонок для таблиц выдач. Отличия MyProfile/UserProfile — только
/// в наборе колонок: библиотекарю нужны «Выдана», «Штраф», «Продлено»,
/// читателю — компактный набор.
/// Даты в DTO приходят в UTC: Template и FilterText приводятся к локальному дню,
/// Value остаётся UTC для сортировки.
/// </summary>
public static class UserBorrowsColumns
{
    /// <param name="localizer">Локализатор общих ресурсов UI.</param>
    /// <param name="showBorrowDate">Добавить колонку «Выдана».</param>
    /// <param name="showExtendedDays">Добавить колонку «Продлено» (только библиотекарю).</param>
    /// <param name="penaltyDisplay">Функция расчёта штрафа для отображения. null — без колонки «Штраф».</param>
    /// <param name="maxExtendDeadlineDays">Лимит продления для цветовой индикации колонки «Продлено».</param>
    public static List<DataGridColumn<BorrowedBookDTO>> CreateActive(
        IStringLocalizer<SharedResources> localizer,
        bool showBorrowDate = false,
        bool showExtendedDays = false,
        Func<BorrowedBookDTO, decimal>? penaltyDisplay = null,
        int maxExtendDeadlineDays = 14)
    {
        var columns = new List<DataGridColumn<BorrowedBookDTO>>
        {
            new() { Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Book)],   Value = b => b.BookTitle, Width = showExtendedDays ? 240 : 250 },
            new() { Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Author)],   Value = b => b.BookAuthor, Width = 180 },
            new() { Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Room)], Value = b => b.RoomName,  Width = showBorrowDate ? 120 : 130 }
        };

        if (showBorrowDate)
        {
            columns.Add(new()
            {
                Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Borrowed)],
                Width = 100,
                FilterKind = FilterKind.Date,
                Value = b => b.Borrow,
                FilterText = b => b.Borrow.ToLocalTime().ToString("yyyy-MM-dd"),
                Template = item => b => b.AddContent(0, item.Borrow.ToLocalTime().ToString("dd.MM.yyyy"))
            });
        }

        columns.Add(new()
        {
            Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Deadline)],
            Width = 150,
            FilterKind = FilterKind.Date,
            Value = b => b.Deadline,
            FilterText = b => b.Deadline?.ToLocalTime().ToString("yyyy-MM-dd") ?? "",
            Template = item => b =>
            {
                if (!item.Deadline.HasValue) { b.AddContent(0, "—"); return; }
                if (item.Deadline.Value < DateTime.UtcNow)
                {
                    var daysOverdue = (int)Math.Ceiling((DateTime.UtcNow - item.Deadline.Value).TotalDays);
                    b.OpenElement(0, "span");
                    b.AddAttribute(1, "style", "color:#a30000;font-weight:600;");
                    b.AddAttribute(2, "title", localizer[nameof(SharedResourceKeys.UserBorrows_OverdueDays), daysOverdue]);
                    b.AddContent(3, $"{item.Deadline.Value.ToLocalTime():dd.MM.yyyy} ⚠");
                    b.CloseElement();
                }
                else
                {
                    b.AddContent(0, item.Deadline.Value.ToLocalTime().ToString("dd.MM.yyyy"));
                }
            }
        });

        if (penaltyDisplay is not null)
        {
            columns.Add(new()
            {
                Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Penalty)],
                Width = 120,
                FilterKind = FilterKind.Number,
                Value = b => penaltyDisplay(b),
                FilterText = b => penaltyDisplay(b).ToString("0.##"),
                Template = item => b =>
                {
                    var amount = penaltyDisplay(item);
                    if (amount <= 0) { b.AddContent(0, "—"); return; }
                    b.OpenElement(0, "span");
                    b.AddAttribute(1, "style", "color:#a30000;font-weight:600;");
                    b.AddContent(2, $"{amount:0.##} ₽");
                    b.CloseElement();
                }
            });
        }

        if (showExtendedDays)
        {
            columns.Add(new()
            {
                Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Extended)],
                Width = 130,
                FilterKind = FilterKind.Number,
                Value = b => b.TotalExtendedDays,
                FilterText = b => b.TotalExtendedDays.ToString(),
                Template = item => b =>
                {
                    var ext = item.TotalExtendedDays;
                    var color = ext >= maxExtendDeadlineDays ? "#a30000"
                              : ext > 0 ? "#a85b00"
                              : "#555";
                    b.OpenElement(0, "span");
                    b.AddAttribute(1, "style", $"color:{color};");
                    b.AddContent(2, localizer[nameof(SharedResourceKeys.UserBorrows_ExtendedDays), ext, maxExtendDeadlineDays]);
                    b.CloseElement();
                }
            });
        }

        return columns;
    }

    /// <summary>Колонки для истории возвратов — одинаковый набор в обоих профилях.</summary>
    public static List<DataGridColumn<BorrowedBookDTO>> CreateHistory(
        IStringLocalizer<SharedResources> localizer) => new()
    {
        new() { Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Book)],   Value = b => b.BookTitle, Width = 240 },
        new() { Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Room)], Value = b => b.RoomName,  Width = 130 },
                new()
        {
            Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Borrowed)],
            Width = 100,
            FilterKind = FilterKind.Date,
            Value = b => b.Borrow,
            FilterText = b => b.Borrow.ToLocalTime().ToString("yyyy-MM-dd"),
            Template = item => b => b.AddContent(0, item.Borrow.ToLocalTime().ToString("dd.MM.yyyy"))
        },
        new()
        {
            Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Deadline)],
            Width = 110,
            FilterKind = FilterKind.Date,
            Value = b => b.Deadline,
            FilterText = b => b.Deadline?.ToLocalTime().ToString("yyyy-MM-dd") ?? "",
            Template = item => b => b.AddContent(0, item.Deadline?.ToLocalTime().ToString("dd.MM.yyyy") ?? "—")
        },
        new()
        {
            Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Returned)],
            Width = 120,
            FilterKind = FilterKind.Date,
            Value = b => b.ReturnDate,
            FilterText = b => b.ReturnDate?.ToLocalTime().ToString("yyyy-MM-dd") ?? "",
            Template = item => b => b.AddContent(0, item.ReturnDate?.ToLocalTime().ToString("dd.MM.yyyy") ?? "—")
        },
        new()
        {
            Title = localizer[nameof(SharedResourceKeys.UserBorrows_Column_Penalty)],
            Width = 180,
            FilterKind = FilterKind.Number,
            Value = b => b.Penalty,
            FilterText = b => b.Penalty?.ToString("0.##") ?? "",
            Template = item => b =>
            {
                if (item.Penalty is > 0)
                {
                    b.OpenElement(0, "span");
                    b.AddAttribute(1, "style", "color:#a30000;font-weight:600;margin-right:6px;");
                    b.AddContent(2, $"{item.Penalty.Value:0.##} ₽");
                    b.CloseElement();

                    var (bg, fg, label) = item.IsPenaltyPaid
                        ? ("#e6f7eb", "#0a7f2e", localizer[nameof(SharedResourceKeys.UserBorrows_PenaltyPaid)])
                        : ("#fde7e9", "#a30000", localizer[nameof(SharedResourceKeys.UserBorrows_PenaltyUnpaid)]);

                    b.OpenElement(3, "span");
                    b.AddAttribute(4, "style",
                        $"background:{bg};color:{fg};padding:2px 8px;border-radius:10px;font-size:12px;");
                    b.AddContent(5, label);
                    b.CloseElement();
                }
                else
                {
                    b.AddContent(0, "—");
                }
            }
        }
    };
}