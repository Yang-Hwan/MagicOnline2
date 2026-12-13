using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Assets.Scripts.Exert.BackSys
{
    // Keep guest credentials independent of the last active session so switching accounts
    // never destroys the only way back into an unlinked guest.
    internal static class LoginVault
    {
        static string Key(string name)
        {
            using (var sha = SHA256.Create())
                return "MagicCushion." + name + "." + BitConverter.ToString(
                    sha.ComputeHash(Encoding.UTF8.GetBytes(GameApiClient.BaseUrl))).Replace("-", "");
        }

        internal static string Read(string name) => Access(Key(name), null);
        internal static void Save(string name, string value) => Access(Key(name), value ?? "");

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential)]
        struct Blob { public int size; public IntPtr data; }

        [DllImport("crypt32.dll", SetLastError=true)]
        static extern bool CryptProtectData(ref Blob input, IntPtr desc, IntPtr entropy, IntPtr reserved,
            IntPtr prompt, int flags, out Blob output);
        [DllImport("crypt32.dll", SetLastError=true)]
        static extern bool CryptUnprotectData(ref Blob input, IntPtr desc, IntPtr entropy, IntPtr reserved,
            IntPtr prompt, int flags, out Blob output);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);

        static byte[] Protect(byte[] bytes, bool encrypt)
        {
            var input = new Blob { size = bytes.Length, data = Marshal.AllocHGlobal(bytes.Length) };
            var output = new Blob();
            var nil = IntPtr.Zero;
            try
            {
                Marshal.Copy(bytes, 0, input.data, bytes.Length);
                bool ok = encrypt ? CryptProtectData(ref input,nil,nil,nil,nil,1,out output)
                                  : CryptUnprotectData(ref input,nil,nil,nil,nil,1,out output);
                if (!ok) throw new CryptographicException();
                var result = new byte[output.size];
                Marshal.Copy(output.data, result, 0, output.size);
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(input.data);
                if (output.data != nil) LocalFree(output.data);
            }
        }

        static string Access(string key, string value)
        {
            string path = Path.Combine(Application.persistentDataPath, key + ".bin");
            if (value == null) return File.Exists(path) ? Encoding.UTF8.GetString(Protect(File.ReadAllBytes(path), false)) : "";
            if (value.Length == 0) { File.Delete(path); return ""; }
            Directory.CreateDirectory(Application.persistentDataPath);
            string temp = path + ".tmp";
            File.WriteAllBytes(temp, Protect(Encoding.UTF8.GetBytes(value), true));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return value;
        }
#elif UNITY_ANDROID && !UNITY_EDITOR
        static string Access(string key, string value)
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var vault = new AndroidJavaClass("com.starloft.magic.LoginVault"))
                return value == null ? vault.CallStatic<string>("read",activity,key)
                                     : vault.CallStatic<string>("save",activity,key,value);
        }
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int MagicVault(string key, string value, byte[] buffer, int size);
        static string Access(string key, string value)
        {
            var buffer = new byte[4096];
            int length = MagicVault(key, value, buffer, buffer.Length);
            if (length < 0) throw new CryptographicException();
            return Encoding.UTF8.GetString(buffer, 0, length);
        }
#else
        static string Access(string key, string value)
        {
            if (value == null) return "";
            throw new PlatformNotSupportedException();
        }
#endif
    }
}
