using System.Text;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Pro;

namespace AMKeepSafe.Tests.Pro;

internal static class ProSamples
{
    public static readonly CheckCatalog Catalog = CheckCatalog.Load(new MemoryStream(Encoding.UTF8.GetBytes("""
        {
          "statusLabels": { "good": "Fine", "attention": "Worth a look", "problem": "Needs attention", "info": "Info", "unknown": "Couldn't check" },
          "summary": { "allClear": "No problems found in the things we checked.", "someToLookAt": "Some things are worth a look.", "someNotChecked": "Some couldn't be checked.", "whatWeCheckedLink": "See" },
          "couldNotCheck": { "status": "unknown", "summary": "Couldn't check." },
          "checks": [
            { "id": "firewall", "title": "Firewall", "whatWeCheck": "1", "outcomes": { "ok": { "status": "good", "summary": "On." }, "allOff": { "status": "problem", "summary": "Off.", "howToFix": ["Turn it on."] } } },
            { "id": "backups", "title": "Backups", "whatWeCheck": "2", "outcomes": { "ok": { "status": "good", "summary": "On." }, "nothingOn": { "status": "attention", "summary": "No backups <yet> & more." } } },
            { "id": "smb1", "title": "Old file sharing", "whatWeCheck": "3", "outcomes": { "ok": { "status": "good", "summary": "Off." }, "on": { "status": "attention", "summary": "On." } } }
          ]
        }
        """)));

    public sealed class StubCheck(string id, Func<string> code) : ISafetyCheck
    {
        public string Id => id;

        public IReadOnlyCollection<string> OutcomeCodes => [];

        public Task<CheckOutcome> RunAsync(CheckDefinition definition, CancellationToken cancellationToken) =>
            Task.FromResult(new CheckOutcome(code()));
    }

    public static HistoryItem Item(string id, CheckStatus status) => new(id, id, status, "");

    public static HistoryEntry Entry(DateTimeOffset when, params HistoryItem[] items) => new(when, false, items);

    public sealed class MemoryHistoryStore : ICheckHistoryStore
    {
        public List<HistoryEntry> Saved { get; set; } = [];

        public int Saves { get; private set; }

        public IReadOnlyList<HistoryEntry> Load() => Saved;

        public void Save(IReadOnlyList<HistoryEntry> entries)
        {
            Saves++;
            Saved = entries.ToList();
        }
    }
}
