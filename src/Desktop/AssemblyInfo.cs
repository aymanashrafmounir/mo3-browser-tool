using System.Reflection;

[assembly: AssemblyTitle("Tymra")]
[assembly: AssemblyProduct("Tymra")]
[assembly: AssemblyVersion(BuildVersion.Number + ".0")]
[assembly: AssemblyFileVersion(BuildVersion.Number + ".0")]
[assembly: AssemblyInformationalVersion(BuildVersion.Number)]

internal static class BuildVersion
{
    internal const string Number = "2.2.0";
}
