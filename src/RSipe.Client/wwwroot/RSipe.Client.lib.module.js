// Only in a build with -p:RecordAotProfile=true (RSipe.Client.csproj leaves it out of any other
// build): turns on the AOT profiler. The .NET runtime calls this after it has read its
// configuration, before it starts. The runtime's default sendTo names a method that does not exist
// in .NET 10, so both are set here.
export function onRuntimeConfigLoaded(config) {
    config.aotProfilerOptions = {
        writeAt: 'RSipe.Client.AotProfile.AotProfileRecorder::Stop',
        sendTo: 'System.Runtime.InteropServices.JavaScript.JavaScriptExports::DumpAotProfileData',
    };
}
