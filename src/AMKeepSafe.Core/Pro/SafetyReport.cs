using System.Net;
using System.Text;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Configuration;
using AMKeepSafe.Core.Text;

namespace AMKeepSafe.Core.Pro;

/// <summary>
/// The printable safety report (Pro): a web page saved in Documents that opens in the browser,
/// ready to print or keep. It's only ever saved on this PC (trust rule 8).
/// </summary>
public static class SafetyReport
{
    public static string FileNameFor(DateTimeOffset when) => $"AM Keep Safe report {when.ToLocalTime():yyyy-MM-dd HHmm}.html";

    public static string Build(SafetyCheckSnapshot snapshot, IReadOnlyList<HistoryEntry> history, CheckCatalog catalog)
    {
        var html = new StringBuilder();
        html.AppendLine("<!DOCTYPE html>"); // wording-check: ignore
        html.AppendLine("<html lang=\"en-GB\"><head><meta charset=\"utf-8\">");
        html.AppendLine($"<title>{E(ProText.ReportTitle)} {E(FriendlyText.Date(snapshot.When.ToLocalTime()))}</title>");
        html.AppendLine("<style>");
        html.AppendLine("body{font-family:'Segoe UI',Arial,sans-serif;color:#1b1b1b;max-width:820px;margin:32px auto;padding:0 24px;line-height:1.45}");
        html.AppendLine("h1{font-size:26px;margin:0 0 4px}h2{font-size:19px;margin:28px 0 8px;border-bottom:1px solid #ccc;padding-bottom:4px}");
        html.AppendLine(".muted{color:#555}.result{border:1px solid #ccc;border-left-width:8px;border-radius:4px;padding:10px 14px;margin:10px 0;page-break-inside:avoid}");
        html.AppendLine(".Problem{border-left-color:#b3261e}.Attention{border-left-color:#b26a00}.Good{border-left-color:#1e7b34}.Info,.Unknown{border-left-color:#5f6b7a}");
        html.AppendLine(".status{font-weight:600}table{border-collapse:collapse;width:100%}td,th{text-align:left;padding:6px 8px;border-bottom:1px solid #ddd;vertical-align:top}"); // wording-check: ignore (CSS, not words)
        html.AppendLine("@media print{body{margin:0}.noprint{display:none}}");
        html.AppendLine("</style></head><body>");

        html.AppendLine($"<h1>{E(ProText.ReportTitle)}</h1>");
        html.AppendLine($"<p class=\"muted\">{E(FriendlyText.DateAndTime(snapshot.When.ToLocalTime()))}. AM Keep Safe {E(AppInfo.Version)}.</p>");
        html.AppendLine($"<p class=\"noprint muted\">{E(ProText.ReportPrintTip)}</p>");
        html.AppendLine($"<p><strong>{E(SafetyCheckSummary.Headline(snapshot.Results.ToList(), catalog.Summary))}</strong></p>");
        html.AppendLine($"<p class=\"muted\">{E(ProText.ReportLimits)}</p>");

        html.AppendLine($"<h2>{E(ProText.ReportResultsHeading)}</h2>");
        foreach (var result in SafetyCheckSummary.InDisplayOrder(snapshot.Results))
        {
            html.AppendLine($"<div class=\"result {result.Status}\">");
            html.AppendLine($"<div class=\"status\">{E(catalog.StatusLabels[result.Status])}: {E(result.Title)}</div>");
            html.AppendLine($"<div>{E(result.Summary)}</div>");
            if (result.Items.Count > 0)
            {
                html.AppendLine("<ul>" + string.Concat(result.Items.Select(i => $"<li>{E(i)}</li>")) + "</ul>");
            }

            if (result.Status.NeedsAction() && result.HowToFix.Count > 0)
            {
                html.AppendLine($"<div class=\"muted\">{E(ProText.ReportHowToFix)}</div><ol>" + string.Concat(result.HowToFix.Select(s => $"<li>{E(s)}</li>")) + "</ol>");
            }

            html.AppendLine("</div>");
        }

        var earlier = history.Where(h => h.When < snapshot.When).Take(10).ToList();
        if (earlier.Count > 0)
        {
            html.AppendLine($"<h2>{E(ProText.ReportHistoryHeading)}</h2><table><tr><th>{E(ProText.ReportWhenColumn)}</th><th>{E(ProText.ReportToLookAtColumn)}</th></tr>");
            foreach (var entry in earlier)
            {
                html.AppendLine($"<tr><td>{E(FriendlyText.DateAndTime(entry.When.ToLocalTime()))}</td><td>{E(ProText.DescribeEntry(entry))}</td></tr>");
            }

            html.AppendLine("</table>");
        }

        html.AppendLine($"<p class=\"muted\" style=\"margin-top:28px\">{E(ProText.ReportFooter)}</p>");
        html.AppendLine("</body></html>");
        return html.ToString();
    }

    private static string E(string text) => WebUtility.HtmlEncode(text);
}
