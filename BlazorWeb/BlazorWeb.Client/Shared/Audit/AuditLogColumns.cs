using BlazorWeb.Client.Resources;
using LibApp.Core.Resources;
using BlazorWeb.Components.Shared.DataGrid;
using LibApp.Core.DTO.Entities;
using LibApp.Core.Enums;
using LibApp.Core.Policies;
using Microsoft.Extensions.Localization;

namespace BlazorWeb.Client.Shared.Audit;

/// <summary>
/// Колонки журнала аудита. Общие для полного журнала и локального аудита
/// в профиле пользователя.
/// </summary>
public static class AuditLogColumns
{
    /// <param name="localizer">Локализатор общих ресурсов UI.</param>
    /// <param name="includeUser">
    /// Показывать колонку «Пользователь». В локальном аудите все записи принадлежат
    /// одному пользователю, поэтому колонка не нужна.
    /// </param>
    public static List<DataGridColumn<AuditLogDTO>> Create(
        IStringLocalizer<SharedResources> localizer,
        bool includeUser = true)
    {
        var columns = new List<DataGridColumn<AuditLogDTO>>
        {
            new()
            {
                Title = localizer[nameof(SharedResourceKeys.Audit_Column_Date)],
                Width = 170,
                FilterKind = FilterKind.Date,
                CanFilter = true,
                Value = l => l.Timestamp,
                FilterText = l => l.Timestamp.ToLocalTime().ToString("yyyy-MM-dd"),
                ServerSortKey = "timestamp",
                Template = item => b =>
                    b.AddContent(0, item.Timestamp.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"))
            }
        };

        if (includeUser)
        {
            columns.Add(new DataGridColumn<AuditLogDTO>
            {
                Title = localizer[nameof(SharedResourceKeys.Audit_Column_User)],
                Width = 220,
                CanFilter = true,
                Value = l => l.UserName,
                FilterText = l => l.UserName,
                ServerSortKey = "user"
            });
        }

        columns.AddRange(new[]
        {
            new DataGridColumn<AuditLogDTO>
            {
                Title = localizer[nameof(SharedResourceKeys.Audit_Column_Action)],
                Width = 200,
                CanFilter = true,
                Value = l => l.ActionType,
                FilterKind = FilterKind.Enum,
                EnumType = typeof(AuditActionType),
                EnumLabel = v => ((AuditActionType)v).DisplayName(),
                FilterText = l => l.ActionType.DisplayName(),
                ServerSortKey = "action",
                Template = item => b =>
                {
                    var (bg, fg) = AuditActionStyle.Get(item.ActionType);
                    b.OpenElement(0, "span");
                    b.AddAttribute(1, "style",
                        $"background:{bg};color:{fg};padding:2px 10px;border-radius:10px;font-size:12px;");
                    b.AddContent(2, item.ActionType.DisplayName());
                    b.CloseElement();
                }
            },
            new DataGridColumn<AuditLogDTO>
            {
                Title = localizer[nameof(SharedResourceKeys.Audit_Column_Entity)],
                Width = 130,
                CanFilter = true,
                Value = l => l.EntityType,
                ServerSortKey = "entity"
            },
            new DataGridColumn<AuditLogDTO>
            {
                Title = localizer[nameof(SharedResourceKeys.Audit_Column_EntityId)],
                Width = 130,
                CanFilter = true,
                Value = l => l.EntityId,
                ServerSortKey = "entityId",
                FilterText = l => l.EntityId?.ToString() ?? "",
                Template = item => b => b.AddContent(0, item.EntityId.HasValue
                    ? item.EntityId.Value.ToString("N")[..8]
                    : "—")
            },
            new DataGridColumn<AuditLogDTO>
            {
                Title = localizer[nameof(SharedResourceKeys.Audit_Column_Details)],
                Width = 500,
                CanFilter = true,
                Value = l => l.Details,
                ServerSortKey = "details",
                FilterText = l => l.Details ?? "",
                // Template вместо Value: нужен title с полным текстом и CSS-ellipsis.
                // Value оставлен для фильтрации.
                Template = item => b =>
                {
                    b.OpenElement(0, "span");
                    b.AddAttribute(1, "title", item.Details ?? "");
                    b.AddAttribute(2, "style",
                        "display: inline-block; max-width: 100%; white-space: nowrap; " +
                        "overflow: hidden; text-overflow: ellipsis;");
                    b.AddContent(3, item.Details ?? "");
                    b.CloseElement();
                }
            }
        });

        return columns;
    }
}
