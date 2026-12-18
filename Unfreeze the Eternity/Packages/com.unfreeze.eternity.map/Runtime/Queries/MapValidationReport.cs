using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Unfreeze.Eternity.Map.Queries
{
    public sealed class MapValidationReport
    {
        internal MapValidationReport(IEnumerable<MapDiagnostic> diagnostics)
        {
            var list = new List<MapDiagnostic>(diagnostics);
            Diagnostics = new ReadOnlyCollection<MapDiagnostic>(list);
            int errors = 0;
            int warnings = 0;
            int infos = 0;
            for (int i = 0; i < list.Count; i++)
            {
                switch (list[i].Severity)
                {
                    case MapDiagnosticSeverity.Error:
                        errors++;
                        break;
                    case MapDiagnosticSeverity.Warning:
                        warnings++;
                        break;
                    default:
                        infos++;
                        break;
                }
            }
            ErrorCount = errors;
            WarningCount = warnings;
            InfoCount = infos;
        }

        public IReadOnlyList<MapDiagnostic> Diagnostics { get; }
        public int ErrorCount { get; }
        public int WarningCount { get; }
        public int InfoCount { get; }
        public bool IsValid
        {
            get { return ErrorCount == 0; }
        }
        public bool HasWarnings
        {
            get { return WarningCount > 0; }
        }
    }
}
