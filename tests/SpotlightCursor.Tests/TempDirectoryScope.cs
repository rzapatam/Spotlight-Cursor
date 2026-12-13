using System;
using System.IO;

namespace SpotlightCursor.Tests;

internal sealed class TempDirectoryScope : IDisposable
{
    public string Path { get; }

    public TempDirectoryScope(string prefix = "SpotlightCursorTests_")
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
