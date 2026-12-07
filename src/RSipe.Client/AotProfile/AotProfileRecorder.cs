#if RECORD_AOT_PROFILE
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace RSipe.Client.AotProfile;

/// <summary>
/// Only in a build with <c>-p:RecordAotProfile=true</c>: the AOT profiler hands over the list of
/// methods that ran when <see cref="Stop"/> runs. tools/record-aot-profile calls
/// <see cref="StopAsync"/> after the start.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class AotProfileRecorder
{
    [JSExport]
    public static async Task StopAsync()
    {
        // A timer and a thread pool job first. The browser calls into .NET for these through code
        // that is compiled ahead of time in any case, and that code calls their .NET methods
        // directly: if those are not on the list, the first timer crashes with "null function"
        // (seen 2026-12-07, in TimerQueue.TimerHandler).
        await Task.Delay(1);
        await Task.Run(() => { });
        Stop();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Stop()
    {
    }
}
#endif
