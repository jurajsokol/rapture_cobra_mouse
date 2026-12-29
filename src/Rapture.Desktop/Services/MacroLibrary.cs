using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rapture.Core;

namespace Rapture.Desktop.Services;

public sealed class MacroLibrary
{
    private readonly string path;

    public MacroLibrary() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Rapture", "cobra-macros.bin"))
    {
    }

    public MacroLibrary(string path)
    {
        this.path = path;
        try
        {
            if (File.Exists(path))
            {
                using FileStream stream = File.OpenRead(path);
                byte[] buffer = new byte[CobraMacro.FileSize];
                List<CobraMacro> loaded = [];
                while (stream.Position < stream.Length)
                {
                    stream.ReadExactly(buffer);
                    loaded.Add(CobraMacro.Decode(buffer));
                }
                Items = loaded;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            LoadError = error.Message;
        }
    }

    public event EventHandler? Changed;
    public string? LoadError { get; }
    public IReadOnlyList<CobraMacro> Items { get; private set; } = [];

    public void Update(CobraMacro? original, CobraMacro? replacement)
    {
        if (LoadError is not null)
        {
            throw new InvalidDataException(LoadError);
        }
        List<CobraMacro> updated = Items.ToList();
        if (original is not null)
        {
            updated.Remove(original);
        }
        if (replacement is not null)
        {
            if (updated.Any(item => string.Equals(item.Name, replacement.Name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidDataException("A macro with this name already exists.");
            }
            updated.Add(replacement);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (FileStream stream = File.Create(temporary))
            {
                foreach (CobraMacro item in updated)
                {
                    stream.Write(item.Encode());
                }
            }
            File.Move(temporary, path, true);
        }
        finally
        {
            File.Delete(temporary);
        }
        Items = updated;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
