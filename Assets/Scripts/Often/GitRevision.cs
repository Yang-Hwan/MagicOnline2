using System.IO;
using TMPro;
using UnityEngine;

namespace Assets.Scripts.Often
{
    public static class GitRevision
    {
        const string FileName = "magic-git-revision.txt";
        static string Label(string hash) => $"v{Application.version}  ·  Git {(string.IsNullOrEmpty(hash) ? "확인 불가" : hash)}";

        public static void Show(MonoBehaviour host, TMP_Text label)
        {
#if UNITY_EDITOR
            label.text = Label(ReadHead());
#else
            label.text = Label(cached);
            if (cached == null) host.StartCoroutine(ReadBuild(label));
#endif
        }

#if UNITY_EDITOR
        public static string ReadHead()
        {
            try
            {
                using var git = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git", "rev-parse --short=7 HEAD")
                {
                    WorkingDirectory = Application.dataPath,
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
                });
                if (git.WaitForExit(1500) && git.ExitCode == 0) return git.StandardOutput.ReadToEnd().Trim();
            }
            catch (System.ComponentModel.Win32Exception) { } // Git is optional on build machines.
            return "";
        }

        public sealed class Stamp : UnityEditor.Build.BuildPlayerProcessor
        {
            public override void PrepareForBuild(UnityEditor.Build.BuildPlayerContext context)
            {
                var hash = ReadHead();
                if (hash.Length == 0) Debug.LogWarning("Git 커밋 번호를 확인할 수 없습니다.");
                var path = Path.GetFullPath(Path.Combine("Library", FileName));
                File.WriteAllText(path, hash);
                context.AddAdditionalPathToStreamingAssets(path, FileName);
            }
        }
#else
        static string cached;
        static System.Collections.IEnumerator ReadBuild(TMP_Text label)
        {
            var path = Application.streamingAssetsPath + "/" + FileName;
            // Android packages StreamingAssets inside the APK.
            if (!path.Contains("://")) path = new System.Uri(path).AbsoluteUri;
            using var request = UnityEngine.Networking.UnityWebRequest.Get(path);
            yield return request.SendWebRequest();
            if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success) yield break;
            cached = request.downloadHandler.text.Trim();
            if (label) label.text = Label(cached);
        }
#endif
    }
}
