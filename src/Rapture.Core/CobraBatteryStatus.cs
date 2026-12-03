namespace Rapture.Core;

/// <summary>A battery event. Null fields mean the event did not supply that value.</summary>
public sealed record CobraBatteryStatus(int? Percentage, bool? IsAwake);
