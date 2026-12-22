using System.Text;

namespace Studio4000.Core.Files;

// önce geçiciye yaz, sonra taşı, sonra bir daha oku bak
public static class SafeFile
{
    public static void WriteVerified(string path, byte[] data)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(dir);
        var tmp = Path.Combine(dir, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp");
        try
        {
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                fs.Write(data);
                fs.Flush(true);
            }
            File.Move(tmp, path, overwrite: true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        var back = File.ReadAllBytes(path);
        if (!back.AsSpan().SequenceEqual(data)) throw new IOException($"{path} doğrulanamadı: diske yazılan içerik farklı");
    }

    public static void WriteVerified(string path, string text) => WriteVerified(path, Encoding.ASCII.GetBytes(text));

    public static string Stamp(DateTime? t = null) => (t ?? DateTime.Now).ToString("yyyyMMdd-HHmmss");
}

public sealed class BackupStore(string folder)
{
    public string Folder { get; } = folder;

    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "4000 Studio", "Yedekler");

    public string Save(string name, byte[] data)
    {
        var path = Path.Combine(Folder, name);
        SafeFile.WriteVerified(path, data);
        return path;
    }

    public string Save(string name, string text) => Save(name, Encoding.ASCII.GetBytes(text));
}
