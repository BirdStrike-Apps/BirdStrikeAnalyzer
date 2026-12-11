namespace BirdStrikeAnalyzer.Model;

public interface IDatabase
{
    Task<IReadOnlyList<BirdStrikeSubmission>> GetBirdStrikeSubmissionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BuildingDoors>> GetBuildingDoorsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BirdStrikeConfirmation>> GetBirdStrikeConfirmationsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Reporter>> GetReportersAsync(CancellationToken cancellationToken = default);
    Task CreateReporterAccountAsync(string firstName, string lastName, string email, string password, CancellationToken cancellationToken = default);
    Task UpdateReporterBuildingAsync(Guid reporterId, string? building, CancellationToken cancellationToken = default);
    Task ConfirmBirdStrikeSubmissionAsync(Guid submissionId, CancellationToken cancellationToken = default);
    bool IsAuthenticated { get; }
    string? AuthenticatedRole { get; }
    Task SignInAsync(string email, string password, CancellationToken cancellationToken = default);
    Task SignOutAsync(CancellationToken cancellationToken = default);
    Task AddBuildingDoorAsync(BuildingDoors buildingDoor, CancellationToken cancellationToken = default);
    Task UpdateBuildingDoorAsync(
        BuildingDoors buildingDoor,
        CancellationToken cancellationToken = default);

}
