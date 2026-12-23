using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace ProjectGenesis
{
    internal static class Packer
    {
        private const string SolutionPath = @"..\..\..";

        private static readonly bool IsDebugBuild = false;

        public const string ManifestDebugVersion = "";

        internal static void Main()
        {
            string releasePath = Path.Combine(SolutionPath, "release");

            foreach (string path in Directory.GetFiles(releasePath, "*.zip").Where(File.Exists)) File.Delete(path);

            var manifestObject = IsDebugBuild ? ManifestObject.DebugObject() : ManifestObject.ReleaseObject();

            File.WriteAllText(Path.Combine(releasePath, "manifest.json"), manifestObject.ToJson(), new UTF8Encoding(false));

            var zipName = new StringBuilder(80).Append(manifestObject.Name).Append("-v").Append(ProjectGenesis.VERSION)
               .Append(IsDebugBuild ? $"-{ProjectGenesis.DEBUGVERSION}" : "").Append(".zip").ToString();

            string archive = Path.Combine(SolutionPath, zipName);

            if (File.Exists(archive)) File.Delete(archive);

            ZipFile.CreateFromDirectory(releasePath, archive);

            File.Move(archive, Path.Combine(releasePath, zipName));

            Process.Start("explorer", releasePath);
        }
    }

    public class ManifestObject
    {
        public string Name { get; set; }

        public string VersionNumber { get; set; }

        public string WebsiteURL { get; set; } = "https://github.com/Awbugl/ProjectGenesis";

        public string Description { get; set; }

        public string[] Dependencies { get; set; } =
        {
            "DSPModding-DSPCore-0.3.0",
        };

        internal string ToJson()
        {
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.Append("  \"name\": \"").Append(Escape(Name)).AppendLine("\",");
            sb.Append("  \"version_number\": \"").Append(Escape(VersionNumber)).AppendLine("\",");
            sb.Append("  \"website_url\": \"").Append(Escape(WebsiteURL)).AppendLine("\",");
            sb.Append("  \"description\": \"").Append(Escape(Description)).AppendLine("\",");
            sb.AppendLine("  \"dependencies\": [");
            for (int i = 0; i < Dependencies.Length; i++)
            {
                sb.Append("    \"").Append(Escape(Dependencies[i])).Append("\"");
                sb.AppendLine(i + 1 < Dependencies.Length ? "," : "");
            }
            sb.AppendLine("  ]");
            sb.Append("}");
            return sb.ToString();
        }

        private static string Escape(string value) =>
            (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");

        internal static ManifestObject DebugObject()
        {
            return new ManifestObject
            {
                Name = "GenesisBook_Experimental",
                VersionNumber = Packer.ManifestDebugVersion,
                Description =
                    "【测试版本】构建真实宇宙，撰写创世之书。新矿物，新材料，新配方，新科技，新机制。[Test Build]Construct Real Universe. Then leave a GenesisBook. New vein, new material, new recipe, new technology, new structure.",
            };
        }

        internal static ManifestObject ReleaseObject()
        {
            return new ManifestObject
            {
                Name = "GenesisBook",
                VersionNumber = ProjectGenesis.VERSION,
                Description =
                    "构建真实宇宙，撰写创世之书。新矿物，新材料，新配方，新科技，新机制。Construct Real Universe. Then leave a GenesisBook. New vein, new material, new recipe, new technology, new structure.",
            };
        }
    }
}
