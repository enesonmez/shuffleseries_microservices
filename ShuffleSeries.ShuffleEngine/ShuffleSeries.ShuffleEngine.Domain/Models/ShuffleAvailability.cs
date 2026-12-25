namespace ShuffleSeries.ShuffleEngine.Domain.Models;

/// <summary>A country and a platform where a title can be watched.</summary>
public readonly record struct ShuffleAvailability(string CountryCode, Guid PlatformId);
