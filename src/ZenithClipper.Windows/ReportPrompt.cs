using System.Text.Json.Nodes;

namespace ZenithClipper.Windows;

/// <summary>Asks whether to send problems saved since last time (anonymous; see CrashReports).</summary>
static class ReportPrompt
{
    public static void Offer()
    {
        var pending = CrashReports.Pending(); if (pending.Length == 0 || CrashReports.Choice != "ask") return;
        string first = CrashReports.Describe(pending[0]);
        string summary = JsonNode.Parse(first)?["message"]?.ToString() ?? "a problem";
        var send = new TaskDialogButton("Send report"); var no = new TaskDialogButton("Don't send");
        var page = new TaskDialogPage
        {
            Caption = "ZenithClipper",
            Heading = pending.Length == 1 ? "ZenithClipper ran into a problem" : $"ZenithClipper ran into {pending.Length} problems",
            Text = summary + "\n\nSend an anonymous report so it gets fixed? It includes the error, the version, recent engine log lines and your specs. Never your account, name or files.",
            Icon = TaskDialogIcon.Warning,
            Buttons = { send, no },
            Verification = new TaskDialogVerificationCheckBox("Always send without asking"),
            Expander = new TaskDialogExpander { CollapsedButtonText = "What's included", ExpandedButtonText = "Hide", Text = first.Length > 4000 ? first[..4000] + "\n..." : first },
        };
        var pick = TaskDialog.ShowDialog(page);
        if (pick == send)
        {
            if (page.Verification.Checked) CrashReports.Choice = "always";
            _ = Task.Run(async () => { foreach (var f in pending) await CrashReports.SendAndDeleteAsync(f); });
        }
        else foreach (var f in pending) CrashReports.Discard(f);
    }
}
