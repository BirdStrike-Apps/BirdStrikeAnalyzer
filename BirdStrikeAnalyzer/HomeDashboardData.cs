namespace BirdStrikeAnalyzer.Model;

/// <summary>One building's confirmed-strike count and geographic position.</summary>
public sealed record BuildingReportCount(string Name, float X, float Y, int Count, double? Latitude = null, double? Longitude = null);

