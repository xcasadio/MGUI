using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using MGUI.Core.UI.XAML;

namespace MGUI.Tests.Xaml;

/// <summary>ADR-0051: reading XAML while a collectible assembly is loaded (the scripts of a host, a plugin) does not prevent its unloading.
/// The default schema context of <c>System.Xaml</c> does: it keeps every loaded assembly in a static cache at the first lookup of an
/// <c>assembly=</c> name.<para/>
/// In the collection that never runs in parallel: another test reading XAML with the default context at the same time would hold the assembly.</summary>
[Collection(DataBindingRegistryCollection.Name)]
public class XamlAssemblyUnloadTests
{
    private const string Ns = "clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core";
    private const string WindowMarkup = "<Window xmlns=\"" + Ns + "\" Width=\"100\" Height=\"50\"><TextBlock Text=\"Hi\" /></Window>";

    [Fact]
    public void ReadingAWindow_DoesNotKeepALoadedAssembly()
        => AssertCollectedAfterReading(() => Assert.NotNull(XAMLParser.ParseWindowDefinition(XamlDocumentSource.FromString(WindowMarkup))));

    [Fact]
    public void ReadingAnObjectDefinition_DoesNotKeepALoadedAssembly()
        => AssertCollectedAfterReading(() => Assert.NotNull(XAMLParser.ParseObjectDefinition<Window>(XamlDocumentSource.FromString(WindowMarkup))));

    [Theory]
    [InlineData("MGUI.Core")]
    [InlineData("mgui.core")]
    [InlineData("MGUI.Core, Culture=neutral, PublicKeyToken=null")]
    [InlineData("MGUI.Core, Version=250.0.0.0")]
    [InlineData("MGUI")]
    [InlineData("MGUI.Missing")]
    [InlineData("System.Private.CoreLib, PublicKeyToken=7cec85d7bea7798e")]
    [InlineData("System.Private.CoreLib, PublicKeyToken=0123456789abcdef")]
    public void AnAssemblyName_ResolvesAsWithTheDefaultContext(string assemblyName)
    {
        var expected = Resolve(new System.Xaml.XamlSchemaContext(), assemblyName);

        Assert.Same(expected, Resolve(new UnloadSafeXamlSchemaContext(), assemblyName));
    }

    private static Assembly Resolve(System.Xaml.XamlSchemaContext context, string assemblyName)
        => (Assembly)typeof(System.Xaml.XamlSchemaContext)
            .GetMethod("OnAssemblyResolve", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(context, [assemblyName]);

    private static void AssertCollectedAfterReading(Action read)
    {
        var assembly = LoadReadAndUnload(read);

        for (var i = 0; i < 10 && assembly.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(assembly.IsAlive, "The assembly is still loaded after its context was unloaded.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference LoadReadAndUnload(Action read)
    {
        AssemblyLoadContext context = new("XamlAssemblyUnloadTests", isCollectible: true);
        var assembly = context.LoadFromStream(CreateAssembly());
        Assert.Contains(assembly, AppDomain.CurrentDomain.GetAssemblies());

        read();

        context.Unload();
        return new WeakReference(assembly);
    }

    private static MemoryStream CreateAssembly()
    {
        PersistedAssemblyBuilder builder = new(new AssemblyName("MGUI.Tests.Unloadable"), typeof(object).Assembly);
        builder.DefineDynamicModule("MGUI.Tests.Unloadable").DefineType("Script", TypeAttributes.Public).CreateType();
        MemoryStream stream = new();
        builder.Save(stream);
        stream.Position = 0;
        return stream;
    }
}
