using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace OpenVisionLab
{
    public sealed class WorkbenchStepBundle
    {
        private const string Extension = ".bundle.xml";
        private readonly string path;
        private readonly byte[] revision;
        private static readonly object LibraryGate = new();

        private WorkbenchStepBundle(string path)
        {
            this.path = path;
            byte[] bytes = File.ReadAllBytes(path);
            revision = SHA256.HashData(bytes);
            using var content = new MemoryStream(bytes);
            var xml = ValidateRoot(XElement.Load(content), path);
            Name = xml.Element("Name")?.Value?.Trim() ?? string.Empty;
            Description = xml.Element("Description")?.Value ?? string.Empty;
            if (!IsValidName(Name) || Description.Length > 400) throw new InvalidDataException(path);
        }

        public string Name { get; }
        public string Description { get; }

        internal static WorkbenchStepBundle[] ReadLibrary(string folder) => !Directory.Exists(folder)
            ? Array.Empty<WorkbenchStepBundle>()
            : Directory.EnumerateFiles(folder, "*" + Extension)
                .Select(file => new WorkbenchStepBundle(file))
                .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

        internal static bool Save(string folder, string name, string description, VisionPipeline part)
        {
            if (!IsValidName(name) || description.Length > 400) throw new ArgumentException(nameof(name));
            lock (LibraryGate)
            {
                if (ReadLibrary(folder).Any(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))) return false;
                string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name.ToUpperInvariant())));
                string path = Path.Combine(folder, key + Extension);
                if (File.Exists(path)) path = Path.Combine(folder, Guid.NewGuid().ToString("N") + Extension);
                Directory.CreateDirectory(folder);
                using var stream = new MemoryStream(VisionPipelineExecutionPlan.SerializePipeline(part));
                var xml = new XElement("WorkbenchStepBundle", new XElement("Name", name),
                    new XElement("Description", description), XDocument.Load(stream).Root);
                Write(xml, path, overwrite: false);
                return true;
            }
        }

        internal static bool IsValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 80;

        internal static WorkbenchStepBundle Read(string path) => new(path);

        internal bool Update(string folder, string name, string description)
        {
            if (!IsValidName(name) || description.Length > 400) throw new ArgumentException(nameof(name));
            lock (LibraryGate)
            {
                var xml = ReadCurrent();
                if (ReadLibrary(folder).Any(item => !string.Equals(item.path, path, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))) return false;
                xml.SetElementValue("Name", name);
                xml.SetElementValue("Description", description);
                Write(xml, path, overwrite: true);
                return true;
            }
        }

        internal void Delete()
        {
            lock (LibraryGate)
            {
                _ = ReadCurrent();
                File.Delete(path);
            }
        }

        internal void Export(string destination) => Write(ReadCurrent(), destination, overwrite: true);

        internal VisionPipeline ReadPipeline()
        {
            var pipelineElement = ReadCurrent().Element("VisionPipeline") ?? throw new InvalidDataException(path);
            using var reader = pipelineElement.CreateReader();
            var fragment = (VisionPipeline)new XmlSerializer(typeof(VisionPipeline)).Deserialize(reader);
            if (fragment?.Steps?.Count > 0 && fragment.Steps.All(step => step != null && !string.IsNullOrWhiteSpace(step.ToolType)))
                return fragment;
            throw new InvalidDataException(path);
        }

        private XElement ReadCurrent()
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (!revision.SequenceEqual(SHA256.HashData(bytes)))
                throw new InvalidDataException(OpenVisionLanguageService.T("Workbench.Edit.BundleChanged"));
            using var stream = new MemoryStream(bytes);
            return ValidateRoot(XElement.Load(stream), path);
        }

        private static XElement ValidateRoot(XElement root, string file)
        {
            if (root.Name != "WorkbenchStepBundle") throw new InvalidDataException(file);
            return root;
        }

        private static void Write(XElement xml, string destination, bool overwrite)
        {
            string temporary = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(destination)),
                Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                xml.Save(temporary);
                File.Move(temporary, destination, overwrite);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        internal static bool IsStorageError(Exception error) =>
            error is IOException or InvalidDataException or XmlException or InvalidOperationException or UnauthorizedAccessException or ArgumentException;
    }
}
