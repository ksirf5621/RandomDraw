using System.Runtime.InteropServices;
using System.Text;
using Windows.Storage;

namespace RandomDraw_App.Services;

internal static class AppStoragePaths
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFamilyName(ref uint length, StringBuilder? name);

    private static readonly Lazy<string> RootLazy = new(ResolveRoot);

    public static string Root => RootLazy.Value;

    private static string ResolveRoot()
    {
        var attempts = new List<string>();

        try
        {
            // Preferred on a normal installation: the packaged app's own LocalState.
            string packaged = ApplicationData.Current.LocalFolder.Path;
            Directory.CreateDirectory(packaged);
            return packaged;
        }
        catch (Exception ex)
        {
            attempts.Add("ApplicationData: " + ex.Message);
        }

        string localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string family = GetPackageFamilyName();

        var candidates = new List<string>();
        if (!string.IsNullOrEmpty(localAppData) && !string.IsNullOrEmpty(family))
        {
            // The package identity registry can be unavailable in a developer
            // registration (ApplicationData throws), while the package profile
            // directory itself remains writable. Use it directly.
            candidates.Add(Path.Combine(localAppData, "Packages", family, "LocalState", "RandomDraw"));
            candidates.Add(Path.Combine(localAppData, "Packages", family, "LocalCache", "Local", "RandomDraw"));
        }

        if (!string.IsNullOrEmpty(localAppData))
        {
            candidates.Add(Path.Combine(localAppData, "RandomDraw"));
        }

        candidates.Add(Path.Combine(Path.GetTempPath(), "RandomDraw"));

        foreach (string candidate in candidates)
        {
            try
            {
                Directory.CreateDirectory(candidate);
                return candidate;
            }
            catch (Exception ex)
            {
                attempts.Add(candidate + ": " + ex.Message);
            }
        }

        // Some developer-registration launches run with a write-restricted token.
        // Keep the UI usable in that environment: persistence services already
        // treat IO failures as non-fatal, so return a deterministic path here.
        return Path.Combine(Path.GetTempPath(), "RandomDraw");
    }

    private static string GetPackageFamilyName()
    {
        try
        {
            uint length = 0;
            int result = GetCurrentPackageFamilyName(ref length, null);
            if (length == 0)
            {
                return string.Empty;
            }

            var builder = new StringBuilder((int)length);
            result = GetCurrentPackageFamilyName(ref length, builder);
            return result == 0 ? builder.ToString() : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string ForFile(params string[] parts)
    {
        var path = Path.Combine(new[] { Root }.Concat(parts).ToArray());
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            try
            {
                Directory.CreateDirectory(directory);
            }
            catch
            {
                // Load/Save catch IO failures; initialization must not crash the app.
            }
        }

        return path;
    }
}
