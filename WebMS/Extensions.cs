using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Globalization;
using System.Text.Json;

namespace WebMS;

public static class Extensions
{
    public static bool IsAjax(this HttpRequest request)
    {
        return request.Headers.XRequestedWith == "XMLHttpRequest";
    }

    public static string GoBack(this HttpRequest request, string fallback = "/")
    {
        var referer = request.Headers.Referer.ToString();

        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) &&
            string.Equals(uri.Authority, request.Host.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return uri.PathAndQuery;
        }

        return fallback;
    }

    public static bool IsValid(this ModelStateDictionary ms, string key)
    {
        return ms.GetFieldValidationState(key) == ModelValidationState.Valid;
    }

    public static string ToTitle(this string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return input;

        TextInfo textInfo = CultureInfo.CurrentCulture.TextInfo;
        return textInfo.ToTitleCase(input.Trim().ToLower());
    }


    public static string GetPopupUrl(this IUrlHelper url, string controller, string action, Guid? id = null)
    {
        var q = url.ActionContext.HttpContext.Request.Query;
        return url.Action(action, controller, new
        {
            id,
            search = q["search"].ToString(),
            sort = q["sort"].ToString(),
            dir = q["dir"].ToString(),
            page = q["page"].ToString()
        }) ?? string.Empty;
    }

    public static DateOnly ToDateOnly(this DateTime dt)
    {
        return DateOnly.FromDateTime(dt);
    }

    public static TimeOnly ToTimeOnly(this DateTime dt)
    {
        return TimeOnly.FromDateTime(dt);
    }

    //Session Extensions
    public static void Set<T>(this ISession session, string key, T value)
    {
        session.SetString(key, JsonSerializer.Serialize(value));
    }

    public static T? Get<T>(this ISession session, string key)
    {
        var value = session.GetString(key);
        return value == null ? default : JsonSerializer.Deserialize<T>(value);
    }
}
