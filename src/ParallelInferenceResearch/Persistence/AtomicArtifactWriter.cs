using System.Security.Cryptography;
using System.Text;

namespace ParallelInferenceResearch.Persistence;

/// <summary>
/// Atomic temp+rename writers for immutable M7 artifacts.
/// </summary>
public static class AtomicArtifactWriter
{
    public static void WriteTextAtomic(string destinationPath, string contents, bool allowOverwrite = false)
    {
        ArgumentNullException.ThrowIfNull(contents);
        var full = Path.GetFullPath(destinationPath);
        var dir = Path.GetDirectoryName(full) ?? throw new InvalidOperationException("Invalid destination path.");
        Directory.CreateDirectory(dir);

        if (File.Exists(full) && !allowOverwrite)
        {
            throw new InvalidOperationException(
                $"Refusing to overwrite immutable artifact '{full}'.");
        }

        var tmp = Path.Combine(dir, $"{Path.GetFileName(full)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(contents);
                writer.Flush();
                fs.Flush(flushToDisk: true);
            }

            File.Move(tmp, full, overwrite: allowOverwrite);
        }
        finally
        {
            if (File.Exists(tmp))
            {
                try
                {
                    File.Delete(tmp);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }

    public static string Sha256OfFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static string Sha256OfUtf8Text(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }
}
