using System.Reflection;

#if UseWPF
using System.Xaml;
#else
using Portable.Xaml;
#endif

namespace MGUI.Core.UI.XAML;

/// <summary>Resolves the assembly named by a <c>clr-namespace:...;assembly=...</c> namespace as the default context does, the most recently loaded
/// match first, but without the static cache of <c>System.Xaml</c>.<para/>
/// That cache keeps a strong reference to every assembly loaded at the time of a lookup, whether it matches or not, and is never emptied: reading any
/// XAML document while a collectible <see cref="System.Runtime.Loader.AssemblyLoadContext"/> is loaded would prevent its unloading for the rest of
/// the process.</summary>
internal sealed class UnloadSafeXamlSchemaContext : XamlSchemaContext
{
    protected override Assembly OnAssemblyResolve(string assemblyName)
    {
        if (string.IsNullOrEmpty(assemblyName))
        {
            return null;
        }

        AssemblyName Requested = new(assemblyName);
        var LoadedAssemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (var i = LoadedAssemblies.Length - 1; i >= 0; i--)
        {
            if (IsMatch(LoadedAssemblies[i], Requested))
            {
                return LoadedAssemblies[i];
            }
        }

        if (TryLoad(Requested, out var Loaded))
        {
            return Loaded;
        }

        //  Same second attempt as the default context: any version and culture of an assembly that was asked for precisely.
        AssemblyName AnyVersion = new(Requested.Name);
        AnyVersion.SetPublicKeyToken(Requested.GetPublicKeyToken());
        return TryLoad(AnyVersion, out Loaded) ? Loaded : null;
    }

    private static bool IsMatch(Assembly Candidate, AssemblyName Requested)
    {
        //  Most candidates are refused on their simple name, which starts the full name: parse only the others.
        var FullName = Candidate.FullName;
        if (FullName == null || !FullName.StartsWith(Requested.Name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        AssemblyName Name = new(FullName);
        return string.Equals(Name.Name, Requested.Name, StringComparison.OrdinalIgnoreCase)
            && (Requested.Version == null || Requested.Version.Equals(Name.Version))
            && (Requested.CultureInfo == null || Requested.CultureInfo.Equals(Name.CultureInfo))
            && (Requested.GetPublicKeyToken() is not { } Token || Token.AsSpan().SequenceEqual(Name.GetPublicKeyToken()));
    }

    private static bool TryLoad(AssemblyName Name, out Assembly Loaded)
    {
        try
        {
            Loaded = Assembly.Load(Name);
            return true;
        }
        catch (Exception ex) when (ex is IOException or BadImageFormatException)
        {
            Loaded = null;
            return false;
        }
    }
}
