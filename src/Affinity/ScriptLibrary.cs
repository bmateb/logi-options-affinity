namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>Builds the scripts sent to Affinity and reads their answers.</summary>
    public static class ScriptLibrary
    {
        private const String Marker = "@@logi@@";

        private static readonly Lazy<String> Library = new(() =>
        {
            using var stream = typeof(ScriptLibrary).Assembly.GetManifestResourceStream("affinity.js");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        });

        public static String Command(String name) => Call(name, "null");

        public static String Turn(String name, Int32 ticks) => Call(name, ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));

        public static String Reset(String name) => Call(name, "'reset'");

        /// <summary>Wraps a user's own script so that <c>ticks</c> is available in it (0 for a button).</summary>
        public static String UserScript(String code, Int32 ticks) => $"((ticks) => {{\n{code}\n}})({ticks.ToString(System.Globalization.CultureInfo.InvariantCulture)});";

        /// <summary>Returns the value a library call reported, or throws the error it reported.</summary>
        public static String ReadAnswer(String output)
        {
            var line = output.Split('\n').LastOrDefault(l => l.Contains(Marker, StringComparison.Ordinal))
                ?? throw new AffinityException(String.IsNullOrWhiteSpace(output) ? "Affinity gave no answer." : output.Trim());

            var json = line[(line.IndexOf(Marker, StringComparison.Ordinal) + Marker.Length)..];
            var answer = JsonNode.Parse(json[..(json.LastIndexOf('}') + 1)]);
            return (String)answer["error"] is { } error ? throw new AffinityException(error) : (String)answer["value"];
        }

        private static String Call(String name, String ticks) => $"{Library.Value}\nrun({JsonSerializer.Serialize(name)}, {ticks});\n";
    }
}
