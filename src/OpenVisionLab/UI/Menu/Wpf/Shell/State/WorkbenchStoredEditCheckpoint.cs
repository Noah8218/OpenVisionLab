using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace OpenVisionLab
{
    public sealed class WorkbenchStoredEditCheckpoint
    {
        internal WorkbenchStoredEditCheckpoint(Guid id, DateTimeOffset created, string baseline, XElement definition)
        {
            Id = id;
            Created = created;
            Baseline = baseline;
            Definition = definition;
        }

        internal Guid Id { get; }
        internal DateTimeOffset Created { get; }
        internal string Baseline { get; }
        internal XElement Definition { get; }
        private int StepCount => Definition.Element("Steps")?.Elements("Step").Count() ?? 0;
        public string Label => string.Format(CultureInfo.CurrentCulture,
            OpenVisionLanguageService.T("Workbench.Edit.StoredCheckpointLabel"), Created.ToLocalTime(), StepCount);

        internal VisionPipeline ReadPipeline()
        {
            using var reader = Definition.CreateReader();
            return new XmlSerializer(typeof(VisionPipeline)).Deserialize(reader) as VisionPipeline
                ?? throw new InvalidDataException();
        }

        internal static string ScopeFolder(string root, string pipelineFile)
        {
            string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pipelineFile.ToUpperInvariant())));
            return Path.Combine(root, key);
        }

        internal static WorkbenchStoredEditCheckpoint[] Read(string folder, string scope)
        {
            if (!Directory.Exists(folder)) return Array.Empty<WorkbenchStoredEditCheckpoint>();
            return Directory.EnumerateFiles(folder, "*.checkpoint.xml")
                .Select(path => ReadFile(path, scope)).OrderByDescending(item => item.Created).ToArray();
        }

        internal static WorkbenchStoredEditCheckpoint ReadFile(string file, string scope)
        {
            var root = XElement.Load(file);
            var definition = root.Element("VisionPipeline");
            if (root.Name != "WorkbenchEditCheckpoint" || (string)root.Attribute("version") != "1"
                || !string.Equals((string)root.Attribute("scope"), scope, StringComparison.OrdinalIgnoreCase)
                || !Guid.TryParseExact(Path.GetFileName(file).Split('.')[0], "N", out var id)
                || !DateTimeOffset.TryParseExact((string)root.Attribute("created"), "O", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var created)
                || root.Attribute("baseline") is not XAttribute baseline || definition == null)
                throw new InvalidDataException(file);
            return new WorkbenchStoredEditCheckpoint(id, created, baseline.Value, definition);
        }

        internal static string FilePath(string folder, Guid id) => Path.Combine(folder, id.ToString("N") + ".checkpoint.xml");

        internal static Guid Save(string folder, string scope, string baseline, VisionPipeline pipeline)
        {
            Directory.CreateDirectory(folder);
            Guid id = Guid.NewGuid();
            string temporary = Path.Combine(folder, id.ToString("N") + ".tmp");
            using var xml = new MemoryStream(VisionPipelineExecutionPlan.SerializePipeline(pipeline));
            var root = new XElement("WorkbenchEditCheckpoint", new XAttribute("version", 1), new XAttribute("scope", scope),
                new XAttribute("created", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)),
                new XAttribute("baseline", baseline), XDocument.Load(xml).Root);
            try
            {
                root.Save(temporary);
                File.Move(temporary, FilePath(folder, id));
                return id;
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
