using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace FORM.Revit
{
    // Finds and downloads published families. It does not use the Revit API, so it can run off the Revit thread.
    // The catalog location comes from form.config.json: an https address or a folder path (e.g. synced SharePoint).
    internal sealed class FamilyLibrary
    {
        internal const string FamilyName = "CWK_Kitchen_Module_RVT24";
        private const string CatalogFileName = "catalogo.json";
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };

        private readonly string catalogLocation;
        private readonly string cacheFolder;

        internal FamilyLibrary(string catalogLocation, string cacheFolder)
        {
            this.catalogLocation = catalogLocation;
            this.cacheFolder = cacheFolder;
        }

        internal static FamilyLibrary FromConfig()
        {
            string configPath = Path.Combine(
                Path.GetDirectoryName(typeof(FamilyLibrary).Assembly.Location), "form.config.json");
            if (!File.Exists(configPath))
                throw new FileNotFoundException("Falta el archivo de configuración form.config.json.", configPath);
            LibraryConfig config = ReadJson<LibraryConfig>(File.ReadAllBytes(configPath));
            if (string.IsNullOrWhiteSpace(config.CatalogLocation))
                throw new InvalidDataException("form.config.json no indica catalogLocation.");

            return new FamilyLibrary(
                Environment.ExpandEnvironmentVariables(config.CatalogLocation.Trim()),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FORM", "Familias"));
        }

        // Returns the latest published family. Without access to the library, falls back to the last download.
        internal PublishedFamily GetPublished()
        {
            string cachedCatalog = Path.Combine(cacheFolder, CatalogFileName);
            try
            {
                byte[] catalogBytes = ReadBytes(catalogLocation);
                CatalogEntry entry = FindEntry(catalogBytes);
                string path = GetCachePath(entry);
                if (!HasExpectedHash(path, entry.Sha256))
                {
                    byte[] content = ReadBytes(ResolveFile(entry.File));
                    if (!HashMatches(content, entry.Sha256))
                        throw new InvalidDataException("El archivo descargado no coincide con el del catálogo.");
                    WriteFile(path, content);
                }
                WriteFile(cachedCatalog, catalogBytes);
                return new PublishedFamily(path, entry.Version, null);
            }
            catch (Exception ex)
            {
                PublishedFamily cached = TryGetCached(cachedCatalog, ex.Message);
                if (cached != null) return cached;
                throw new InvalidOperationException("No se pudo descargar la familia publicada: " + ex.Message, ex);
            }
        }

        // Reads only the catalog, without downloading the family.
        internal string GetLatestVersion()
        {
            return FindEntry(ReadBytes(catalogLocation)).Version;
        }

        internal static bool IsNewer(string candidate, string current)
        {
            string[] a = (candidate ?? "").Split('.'), b = (current ?? "").Split('.');
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int x = 0, y = 0;
                if (i < a.Length && !int.TryParse(a[i], out x) || i < b.Length && !int.TryParse(b[i], out y)) return false;
                if (x != y) return x > y;
            }
            return false;
        }

        private PublishedFamily TryGetCached(string cachedCatalog, string reason)
        {
            try
            {
                if (!File.Exists(cachedCatalog)) return null;
                CatalogEntry entry = FindEntry(File.ReadAllBytes(cachedCatalog));
                string path = GetCachePath(entry);
                return HasExpectedHash(path, entry.Sha256) ? new PublishedFamily(path, entry.Version, reason) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static CatalogEntry FindEntry(byte[] catalogBytes)
        {
            Catalog catalog = ReadJson<Catalog>(catalogBytes);
            CatalogEntry entry = (catalog.Families ?? new CatalogEntry[0]).FirstOrDefault(
                f => string.Equals(f.Name, FamilyName, StringComparison.OrdinalIgnoreCase));
            if (entry == null)
                throw new InvalidDataException("El catálogo no contiene la familia " + FamilyName + ".");
            // The version becomes a folder name, so it must not be able to leave the cache folder.
            if (!Regex.IsMatch(entry.Version ?? "", @"\A[0-9]+(\.[0-9]+)*\z"))
                throw new InvalidDataException("La versión del catálogo no es válida.");
            if (!Regex.IsMatch(entry.Sha256 ?? "", @"\A[0-9a-fA-F]{64}\z"))
                throw new InvalidDataException("El catálogo no indica un sha256 válido.");
            if (string.IsNullOrWhiteSpace(entry.File))
                throw new InvalidDataException("El catálogo no indica el archivo de la familia.");
            return entry;
        }

        private string GetCachePath(CatalogEntry entry)
        {
            return Path.Combine(cacheFolder, entry.Version, FamilyName + ".rfa");
        }

        private string ResolveFile(string file)
        {
            return IsWeb(catalogLocation)
                ? new Uri(new Uri(catalogLocation), file).AbsoluteUri
                : Path.Combine(Path.GetDirectoryName(catalogLocation), file);
        }

        private static bool IsWeb(string location)
        {
            return location.IndexOf("://", StringComparison.Ordinal) > 0;
        }

        internal static byte[] ReadBytes(string location)
        {
            if (!IsWeb(location)) return File.ReadAllBytes(location);
            if (!location.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La biblioteca debe usar una dirección https.");
            return Http.GetByteArrayAsync(location).GetAwaiter().GetResult();
        }

        private static void WriteFile(string path, byte[] content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, content);
                File.Copy(temporary, path, true);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private static bool HasExpectedHash(string path, string sha256)
        {
            return File.Exists(path) && HashMatches(File.ReadAllBytes(path), sha256);
        }

        private static bool HashMatches(byte[] content, string sha256)
        {
            using (SHA256 algorithm = SHA256.Create())
            {
                string actual = BitConverter.ToString(algorithm.ComputeHash(content)).Replace("-", "");
                return string.Equals(actual, sha256, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static T ReadJson<T>(byte[] content)
        {
            // DataContractJsonSerializer rejects a UTF-8 byte order mark, which Windows editors often add.
            int start = content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF ? 3 : 0;
            using (MemoryStream stream = new MemoryStream(content, start, content.Length - start))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
        }

        [DataContract]
        private sealed class LibraryConfig
        {
            [DataMember(Name = "catalogLocation")] public string CatalogLocation { get; set; }
        }

        [DataContract]
        private sealed class Catalog
        {
            [DataMember(Name = "families")] public CatalogEntry[] Families { get; set; }
        }

        [DataContract]
        private sealed class CatalogEntry
        {
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "version")] public string Version { get; set; }
            [DataMember(Name = "file")] public string File { get; set; }
            [DataMember(Name = "sha256")] public string Sha256 { get; set; }
        }
    }

    internal sealed class PublishedFamily
    {
        internal PublishedFamily(string path, string version, string offlineReason)
        {
            Path = path;
            Version = version;
            OfflineReason = offlineReason;
        }

        internal string Path { get; private set; }
        internal string Version { get; private set; }

        // Set when the library could not be reached and this is the last downloaded version.
        internal string OfflineReason { get; private set; }
    }
}
