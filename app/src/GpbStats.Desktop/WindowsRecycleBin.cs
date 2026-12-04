using GpbStats.Infrastructure.Sessions;
using Microsoft.VisualBasic.FileIO;

namespace GpbStats.Desktop;

/// <summary>The Windows Recycle Bin, through the shell's own delete.</summary>
public sealed class WindowsRecycleBin : IRecycleBin
{
    public void Send(string path) =>
        FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
}
