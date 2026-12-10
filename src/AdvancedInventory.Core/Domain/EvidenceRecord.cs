using System;
using System.Collections.Generic;

namespace AdvancedInventory.Core.Domain
{
    public sealed class EvidenceRecord
    {
        public string EvidenceId { get; set; }
        public string ItemDefinitionId { get; set; }
        public Dictionary<string, string> Metadata { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);
        public string SourceType { get; set; }
        public string SourceId { get; set; }
        public DateTime CapturedUtc { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public EvidenceRecord Clone()
        {
            return new EvidenceRecord
            {
                EvidenceId = EvidenceId,
                ItemDefinitionId = ItemDefinitionId,
                Metadata = Metadata == null
                    ? new Dictionary<string, string>(StringComparer.Ordinal)
                    : new Dictionary<string, string>(Metadata, StringComparer.Ordinal),
                SourceType = SourceType,
                SourceId = SourceId,
                CapturedUtc = CapturedUtc,
                X = X,
                Y = Y,
                Z = Z
            };
        }
    }
}
