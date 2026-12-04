using GpbStats.Infrastructure.Files;
using Microsoft.Extensions.Options;

namespace GpbStats.Infrastructure.Sessions;

/// <summary>Reports changes in the sessions folder, once the plugin's writes settle.</summary>
public sealed class SessionFolderWatcher(IOptions<SessionFolderOptions> options)
    : QuietWatcher(options.Value.Path, "*.*", subfolders: false, TimeSpan.FromSeconds(1));
