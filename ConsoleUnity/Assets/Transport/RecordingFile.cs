using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace PrismLive.Control
{
    internal static class RecordingFile
    {
        const uint ReplaceExisting = 1;
        const uint WriteThrough = 8;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
        static extern bool MoveFileExW(string existingName, string newName, uint flags);

        // Both names are in the same output directory, so publication is one rename.
        public static void Publish(string completed, string destination, bool replaceExisting)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                uint flags = WriteThrough | (replaceExisting ? ReplaceExisting : 0);
                if (MoveFileExW(completed, destination, flags)) return;
                int code = Marshal.GetLastWin32Error();
                var reason = new Win32Exception(code);
                throw new IOException("保存先を他のアプリで閉じ、書き込み権限を確認してください。 " +
                    destination + "（Windows " + code + "・" + reason.Message + "）", reason);
            }
            if (replaceExisting && File.Exists(destination)) File.Replace(completed, destination, null);
            else File.Move(completed, destination);
        }
    }
}
