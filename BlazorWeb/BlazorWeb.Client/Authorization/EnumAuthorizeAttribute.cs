using LibApp.Core.Enums;
using Microsoft.AspNetCore.Authorization;

namespace BlazorWeb.Client.Authorization;

/// <summary>
/// Аналог серверного <c>EnumAuthorize</c> для Razor-страниц: роли задаются
/// перечислением <see cref="UserRole"/>, а не строками.
/// Работает с <c>AuthorizeRouteView</c> так же, как обычный <see cref="AuthorizeAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public sealed class EnumAuthorizeAttribute : AuthorizeAttribute
{
    public EnumAuthorizeAttribute(UserRole role) => Roles = role.ToString();

    public EnumAuthorizeAttribute(params UserRole[] roles) =>
        Roles = string.Join(",", roles.Select(r => r.ToString()));
}
