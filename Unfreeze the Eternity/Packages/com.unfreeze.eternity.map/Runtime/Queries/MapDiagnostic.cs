using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>One structured validation finding. CellIds is always non-null.</summary>
    public sealed class MapDiagnostic
    {
        internal MapDiagnostic(
            MapDiagnosticCode code,
            MapDiagnosticSeverity severity,
            string message,
            IEnumerable<int> cellIds = null,
            string slotName = null,
            int? linkId = null)
        {
            Code = code;
            Severity = severity;
            Message = message ?? string.Empty;
            CellIds = new ReadOnlyCollection<int>(
                cellIds == null ? new List<int>() : new List<int>(cellIds));
            SlotName = slotName ?? string.Empty;
            LinkId = linkId;
        }

        public MapDiagnosticCode Code { get; }
        public MapDiagnosticSeverity Severity { get; }
        public string Message { get; }
        public IReadOnlyList<int> CellIds { get; }
        public string SlotName { get; }
        public int? LinkId { get; }

        public override string ToString()
        {
            return "[" + Severity + "] " + Code + ": " + Message;
        }
    }
}
