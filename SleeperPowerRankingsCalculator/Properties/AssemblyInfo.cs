using System.Runtime.CompilerServices;

// The console front end drives the same internals the library uses; it is part of
// this component rather than an outside consumer, which uses the public API in
// PowerRankings.cs instead.
[assembly: InternalsVisibleTo("SleeperPowerRankings.Console")]
[assembly: InternalsVisibleTo("SleeperPowerRankings.Tests")]
