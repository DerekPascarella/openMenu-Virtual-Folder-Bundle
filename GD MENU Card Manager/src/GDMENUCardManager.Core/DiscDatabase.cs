using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace GDMENUCardManager.Core
{
    public class DiscDbEntry
    {
        public string Name { get; set; }
        public string Serial { get; set; }
        public string Type { get; set; }
        public string Disc { get; set; }
        public bool? Vga { get; set; }
        public string Region { get; set; }
        public string Version { get; set; }
        public string Date { get; set; }
        public string Folder { get; set; }
        public List<string> AltFolders { get; set; }
        public bool Shrunk { get; set; }

        [JsonIgnore]
        public bool IsUsable => !string.IsNullOrWhiteSpace(Name) && !string.IsNullOrWhiteSpace(Serial);

        [JsonIgnore]
        public bool HasIpData => Disc != null && Vga != null && Version != null && Date != null && Region != null;
    }

    public class DiscDatabase
    {
        public int Version { get; set; } = 1;
        public Dictionary<string, DiscDbEntry> Items { get; set; } = new Dictionary<string, DiscDbEntry>();

        // The digest of Items as of a save that left every game's text files matching
        // its entry. The file omits it otherwise.
        public string SidecarsMatch { get; set; }

        private static readonly JsonSerializerOptions serializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        // Line endings in indented output follow the OS. The digest must not.
        private static readonly JsonSerializerOptions digestOptions = new JsonSerializerOptions(serializerOptions) { WriteIndented = false };

        internal string ItemsDigest() =>
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(Items, digestOptions)));

        public static string GetPath(string sdPath) => Path.Combine(sdPath, Constants.DiscDatabaseFile);

        // A bad database must never block loading. Damage that breaks the
        // JSON document itself drops the whole file and returns null.
        // Schema damage inside one entry drops only that entry. Affected
        // folders take the full parse path and the file is rewritten on save.
        // The reason a file that exists could not be opened or read goes to unreadable.
        public static async Task<DiscDatabase> LoadAsync(string sdPath, Action<string> unreadable = null)
        {
            var path = GetPath(sdPath);
            try
            {
                if (!await Helper.FileExistsAsync(path))
                    return null;

                string json;
                try
                {
                    json = await Helper.ReadAllTextAsync(path);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    unreadable?.Invoke(ex.Message);
                    return null;
                }
                var db = new DiscDatabase();
                using (var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
                {
                    if (doc.RootElement.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.Number)
                        db.Version = v.GetInt32();

                    if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Object)
                        return null;

                    if (doc.RootElement.TryGetProperty("sidecarsMatch", out var match) && match.ValueKind == JsonValueKind.String)
                        db.SidecarsMatch = match.GetString();

                    foreach (var prop in items.EnumerateObject())
                    {
                        try
                        {
                            var entry = JsonSerializer.Deserialize<DiscDbEntry>(prop.Value.GetRawText(), serializerOptions);
                            if (entry != null && entry.IsUsable)
                            {
                                if (entry.AltFolders != null)
                                    entry.AltFolders = entry.AltFolders.Where(f => !string.IsNullOrWhiteSpace(f)).ToList();

                                db.Items[prop.Name] = entry;
                            }
                        }
                        catch (JsonException) { }
                    }
                }
                return db;
            }
            catch
            {
                return null;
            }
        }

        internal string Serialize() => JsonSerializer.Serialize(this, serializerOptions);

        internal static DiscDatabase Parse(string payload)
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number) || number != 1 ||
                !root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Incomplete database payload in save recovery record.");
            RejectDuplicateProperties(root);
            RejectDuplicateProperties(items);
            foreach (var item in items.EnumerateObject())
            {
                if (item.Value.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException("Invalid database entry in save recovery record.");
                RejectDuplicateProperties(item.Value);
            }
            var database = JsonSerializer.Deserialize<DiscDatabase>(payload, serializerOptions);
            if (database == null || database.Version != 1 || database.Items == null ||
                database.Items.Any(x => !CardSaveTransaction.IsNumber(x.Key) || x.Value == null))
                throw new InvalidDataException("Invalid database payload in save recovery record.");
            return database;
        }

        private static void RejectDuplicateProperties(JsonElement element)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in element.EnumerateObject())
                if (!names.Add(property.Name))
                    throw new InvalidDataException("Duplicate database field in save recovery record.");
        }

        // A card pulled the moment this method returns must not lose the file.
        public async Task SaveAsync(string sdPath)
        {
            var path = GetPath(sdPath);
            var json = JsonSerializer.Serialize(this, serializerOptions);
            var tmp = path + ".tmp";
            var bytes = Encoding.UTF8.GetBytes(json);

            using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await stream.WriteAsync(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            await Helper.MoveFileAsync(tmp, path);
        }
    }
}
