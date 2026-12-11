using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedFlow.Extensions;

/// <summary>Small view helpers shared by the Razor views so every screen looks the same (NFR-20).</summary>
public static class Ui
{
    public static string Label(object? value)
    {
        var text = value?.ToString() ?? "";
        if (text == "NoShow") return "No-Show";
        if (text == "RequestBasedDonation") return "Request-based";
        if (text == "GeneralDonation") return "General voluntary";
        return Regex.Replace(text, "(?<=[a-z])(?=[A-Z])", " ");
    }

    public static string BadgeClass(object? status) => status?.ToString() switch
    {
        "Available" or "Active" or "Confirmed" or "Completed" or "Fulfilled" or "Approved" or "Resolved" or "Accepted" => "b-green",
        "Limited" or "Low stock" or "Rejected" or "Suspended" or "Outdated" => "b-red",
        "Pending" or "Interested" or "Participating" or "Reviewed" or "Partially Fulfilled" or "PartiallyFulfilled" or "Full" => "b-navy",
        _ => "b-gray"
    };

    public static IHtmlContent Badge(object? status, string? text = null)
    {
        var label = text ?? Label(status);
        var tag = new TagBuilder("span");
        tag.AddCssClass("badge " + BadgeClass(text ?? status));
        tag.InnerHtml.Append(label);
        return tag;
    }

    /// <summary>Blood type chips: radio buttons styled as pill buttons (matches the design).</summary>
    public static IHtmlContent BloodChips(IEnumerable<SelectListItem> items, string name, string? selected, bool includeAny = false)
    {
        var html = new HtmlContentBuilder();
        html.AppendHtml("<div class=\"chips\" role=\"radiogroup\">");
        var i = 0;
        if (includeAny)
        {
            var any = string.IsNullOrEmpty(selected);
            html.AppendHtml($"<input type=\"radio\" name=\"{name}\" id=\"{name}_any\" value=\"\"{(any ? " checked" : "")} /><label for=\"{name}_any\">Any</label>");
        }
        foreach (var item in items)
        {
            var id = $"{name}_{i++}";
            var chk = item.Value == selected ? " checked" : "";
            html.AppendHtml($"<input type=\"radio\" name=\"{name}\" id=\"{id}\" value=\"{System.Net.WebUtility.HtmlEncode(item.Value)}\"{chk} /><label for=\"{id}\">{System.Net.WebUtility.HtmlEncode(item.Text)}</label>");
        }
        html.AppendHtml("</div>");
        return html;
    }

    public static string Ago(DateTime utc)
    {
        var span = DateTime.UtcNow - utc;
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} min ago";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours} h ago";
        if (span.TotalDays < 30) return $"{(int)span.TotalDays} d ago";
        return utc.ToString("dd/MM/yyyy");
    }

    public static string Date(DateOnly? d) => d?.ToString("dd/MM") ?? "—";
}
