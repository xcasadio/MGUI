using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("MGUI.MonoGame.LegacyRenderer")]
[assembly: InternalsVisibleTo("MGUI.Tests")]
//  The tests of the host engine that draws with this transaction keep its pixels, allocations and device state.
[assembly: InternalsVisibleTo("CasaEngine.Tests")]