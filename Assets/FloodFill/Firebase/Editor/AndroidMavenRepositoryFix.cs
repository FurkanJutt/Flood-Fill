using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace FloodFill.RemoteServices.Editor
{
    /// <summary>
    /// EDM4U can recreate file:////absolute/path repository URLs when resolving
    /// dependencies. Gradle 9 rejects those URLs. Pass the absolute filesystem
    /// path to Gradle instead, letting Gradle construct and escape its file URI.
    /// </summary>
    public sealed class AndroidMavenRepositoryFix : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => int.MaxValue;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            // Unity normally supplies unityLibrary; also support a Gradle root.
            FixFile(Path.Combine(path, "settings.gradle"));
            var parent = Directory.GetParent(path);
            if (parent != null) FixFile(Path.Combine(parent.FullName, "settings.gradle"));
        }

        public static string NormalizeSettings(string settings)
        {
            // Limit the correction to the installed resolver's local-path variable.
            // Do not alter HTTPS repositories, dependency versions or credentials.
            return settings.Replace("def unityProjectPath = $/file:///", "def unityProjectPath = $/");
        }

        static void FixFile(string file)
        {
            if (!File.Exists(file)) return;
            string original = File.ReadAllText(file);
            string corrected = NormalizeSettings(original);
            if (corrected == original) return;
            File.WriteAllText(file, corrected);
            Debug.Log("[Android Build] Corrected resolver local Maven path for Gradle 9.");
        }
    }
}
