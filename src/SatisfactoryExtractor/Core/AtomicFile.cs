using System;
using System.IO;

namespace SatisfactoryExtractor.Core;

internal static class AtomicFile {
    /// <summary>Writes through a temporary file in the same folder, so a reader sees the old or the new content.</summary>
    public static void Write(string path, byte[] bytes) {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";

        try {
            File.WriteAllBytes(temporary, bytes);

            if (File.Exists(path)) {
                File.Replace(temporary, path, null);
            }
            else {
                File.Move(temporary, path);
            }
        }
        finally {
            if (File.Exists(temporary)) {
                File.Delete(temporary);
            }
        }
    }
}
