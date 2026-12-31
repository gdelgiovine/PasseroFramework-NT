using System.Buffers;
using System.Globalization;

namespace Passero.Framework.NT;

/// <summary>Portable file helpers for trusted host paths. No implicit directories, overwrite or path authorization.</summary>
public static class FileUtilities
{
    /// <summary>Read a bounded file into a caller-owned MemoryStream positioned at zero.
    /// The bound is checked both before and during the read; large files should be streamed instead.</summary>
    public static async Task<MemoryStream> ReadToMemoryAsync(string path, int maxBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        cancellationToken.ThrowIfCancellationRequested();
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (file.Length > maxBytes) throw new IOException("File exceeds the configured byte limit.");
        var result = new MemoryStream((int)Math.Min(file.Length, maxBytes));
        var buffer = ArrayPool<byte>.Shared.Rent(Math.Min(maxBytes, 65536));
        try
        {
            int read;
            while ((read = await file.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) != 0)
            {
                if (read > maxBytes - result.Length) throw new IOException("File exceeds the configured byte limit.");
                result.Write(buffer, 0, read);
            }
            cancellationToken.ThrowIfCancellationRequested();
            result.Position = 0;
            return result;
        }
        catch { result.Dispose(); throw; }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }

    /// <summary>Reserve and open a unique output file atomically. Returns the owned stream;
    /// its Name is the reserved path. Never opens/truncates an existing file.</summary>
    public static FileStream CreateUniqueFile(string path, int maxAttempts = 1000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxAttempts);
        string full = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(full) ?? throw new ArgumentException("A filename is required.", nameof(path));
        string name = Path.GetFileName(full);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        string stem = Path.GetFileNameWithoutExtension(name), extension = Path.GetExtension(name);
        for (int i = 0; i < maxAttempts; i++)
        {
            var candidate = i == 0 ? full : Path.Combine(directory, stem + "_" + i.ToString(CultureInfo.InvariantCulture) + extension);
            try { return new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous); }
            catch (IOException) when (File.Exists(candidate) || Directory.Exists(candidate)) { }
        }
        throw new IOException("Could not reserve a unique output filename.");
    }

    /// <summary>Turn untrusted text into a portable leaf filename, not a path.
    /// This does not authorize file access or ensure filesystem-specific length/uniqueness.</summary>
    public static string SanitizeFileName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(name.Select(c => char.IsControl(c) || invalid.Contains(c) || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.', ' ');
        if (safe.Length == 0) return "file";
        string device = safe.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (device is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
            device.Length == 4 && (device.StartsWith("COM", StringComparison.Ordinal) || device.StartsWith("LPT", StringComparison.Ordinal)) &&
            "123456789¹²³".Contains(device[3])) safe = "_" + safe;
        return safe;
    }
}
