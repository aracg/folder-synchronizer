using System.Runtime.InteropServices;

namespace FolderSynchronizer.App
{
    public static class PathComparison
    {
        public static readonly StringComparison Comparison = 
            RuntimeInformation.IsOSPlatform(OSPlatform.Linux)
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;


        public static readonly StringComparer Comparer = StringComparer.FromComparison(Comparison);
    }
}
