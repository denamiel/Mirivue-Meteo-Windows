using System;
using System.IO;
using System.Runtime.InteropServices;

namespace MeteoWindows;
internal static class PackageSupport
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern int GetCurrentPackageFullName(ref uint length,IntPtr packageFullName);
    public static bool HasIdentity {
        get {
            uint length=0;
            int result=GetCurrentPackageFullName(ref length,IntPtr.Zero);
            return result==122&&length>0; // ERROR_INSUFFICIENT_BUFFER for packaged process.
        }
    }
    public static string Folder() {
        string portable=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MeteoWindows");
        if(!HasIdentity)return portable;
        string folder=Windows.Storage.ApplicationData.Current.LocalFolder.Path;
        // First Store launch copies only existing preferences. Never removes or writes portable data.
        try {
            var legacy=Path.Combine(portable,"preferences.json");
            var target=Path.Combine(folder,"preferences.json");
            if(!File.Exists(target)&&File.Exists(legacy)&&new FileInfo(legacy).Length<=65536)
                Preferences.Load(portable).Save(folder);
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return folder;
    }
}
