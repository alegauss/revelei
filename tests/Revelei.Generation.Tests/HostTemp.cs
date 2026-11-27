namespace Revelei.Generation.Tests;

/// <summary>
/// The tests that generate through the host and those that check the temp folder it writes to,
/// run one at a time, so no class sees another's generated file mid-flight.
/// </summary>
[CollectionDefinition(Name)]
public sealed class HostTemp
{
    /// <summary>The collection's name.</summary>
    public const string Name = "host temp folder";
}
