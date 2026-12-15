using BirdStrikeAnalyzer;

namespace BirdStrikeAnalyzer.Model;

/// <summary>Business rules and application operations. UI pages depend on this class, not on Supabase.</summary>
public sealed class BusinessLogic(IDatabase database)
{
    public bool IsAnalyzerAuthenticated => database.IsAuthenticated &&
        string.Equals(database.AuthenticatedRole, "analyst", StringComparison.Ordinal);
    public bool IsAuthenticated => IsAnalyzerAuthenticated;

    public async Task SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        await database.SignInAsync(email, password, cancellationToken);
        if (IsAnalyzerAuthenticated) return;

        await database.SignOutAsync(cancellationToken);
        throw new UnauthorizedAccessException("This account does not have analyzer access.");
    }

    public async Task<IReadOnlyList<BirdStrikeSubmission>> GetBirdStrikeSubmissionsAsync(
        DateTime? start, DateTime? end, string? reporterId, string? notes,
        CancellationToken cancellationToken = default)
    {
        var submissions = await database.GetBirdStrikeSubmissionsAsync(cancellationToken);
        var reporterQuery = reporterId?.Trim();
        var notesQuery = notes?.Trim();
        return submissions
            .Where(item => start is null || (item.ReportDate ?? DateTime.MinValue).Date + (item.ReportTime ?? TimeSpan.Zero) >= start.Value)
            .Where(item => end is null || (item.ReportDate ?? DateTime.MinValue).Date + (item.ReportTime ?? TimeSpan.Zero) <= end.Value)
            .Where(item => string.IsNullOrWhiteSpace(reporterQuery) || (item.ReporterId?.ToString() ?? string.Empty).Contains(reporterQuery, StringComparison.OrdinalIgnoreCase))
            .Where(item => string.IsNullOrWhiteSpace(notesQuery) || (item.ReporterNotes ?? string.Empty).Contains(notesQuery, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => (item.ReportDate ?? DateTime.MinValue).Date + (item.ReportTime ?? TimeSpan.Zero)).ToList();
    }

    public async Task<IReadOnlyList<AnalyzerReport>> GetPendingReportsAsync(CancellationToken cancellationToken = default)
    {
        var submissions = await database.GetBirdStrikeSubmissionsAsync(cancellationToken);
        var confirmations = await database.GetBirdStrikeConfirmationsAsync(cancellationToken);
        var reporters = await database.GetReportersAsync(cancellationToken);
        var doors = await database.GetBuildingDoorsAsync(cancellationToken);
        var photos = await database.GetBirdStrikePhotosAsync(cancellationToken);
        System.Diagnostics.Debug.WriteLine($"Loaded {photos.Count} photo metadata row(s) from public.photos for {submissions.Count} submission(s).");
        var photosBySubmission = photos
            .Where(photo => photo.SubmissionId != Guid.Empty && !string.IsNullOrWhiteSpace(photo.PhotoUrl))
            .GroupBy(photo => photo.SubmissionId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group
                    .Select(photo => photo.PhotoUrl.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList());
        var confirmedIds = confirmations.Select(item => item.SubmissionId).ToHashSet();
        var reporterNames = reporters.ToDictionary(item => item.ReporterId, item =>
            string.IsNullOrWhiteSpace(item.FullName) ? "Unnamed reporter" : item.FullName);
        var doorsById = doors.ToDictionary(item => item.BuildingDoorId);

        return submissions.Where(item => !confirmedIds.Contains(item.SubmissionId)).Select(submission =>
        {
            doorsById.TryGetValue(submission.BuildingDoorId, out var door);
            var reporter = submission.ReporterId is { } id && reporterNames.TryGetValue(id, out var name) ? name : "Unknown reporter";
            var dateTime = (submission.ReportDate ?? DateTime.MinValue).Date + (submission.ReportTime ?? TimeSpan.Zero);
            return new AnalyzerReport
            {
                Id = submission.SubmissionId,
                Reporter = reporter,
                Building = door?.BuildingName ?? "Unknown building",
                Door = door is null ? "Unknown door" : $"Door {door.Door}",
                ReportedAt = new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Local)),
                ReportDateText = submission.ReportDate?.ToString("MMM d, yyyy") ?? "Date not provided",
                ReportTimeText = submission.ReportTime is { } time ? DateTime.Today.Add(time).ToString("h:mm tt") : "Time not provided",
                Notes = submission.ReporterNotes ?? string.Empty,
                PhotoUrls = photosBySubmission.TryGetValue(submission.SubmissionId, out var submissionPhotos)
                    ? submissionPhotos
                    : Array.Empty<string>(),
                IsConfirmed = false
            };
        }).OrderByDescending(item => item.ReportedAt).ToList();
    }

    // Analyzer table and chart require both confirmed and unconfirmed submissions.
    // Keep GetPendingReportsAsync unchanged because other pages use it for review queues.
    public async Task<IReadOnlyList<AnalyzerReport>> GetAnalyzerReportsAsync(CancellationToken cancellationToken = default)
    {
        var submissions = await database.GetBirdStrikeSubmissionsAsync(cancellationToken);
        var confirmations = await database.GetBirdStrikeConfirmationsAsync(cancellationToken);
        var reporters = await database.GetReportersAsync(cancellationToken);
        var doors = await database.GetBuildingDoorsAsync(cancellationToken);
        var photos = await database.GetBirdStrikePhotosAsync(cancellationToken);
        var photosBySubmission = photos
            .Where(photo => photo.SubmissionId != Guid.Empty && !string.IsNullOrWhiteSpace(photo.PhotoUrl))
            .GroupBy(photo => photo.SubmissionId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group
                    .Select(photo => photo.PhotoUrl.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList());
        var confirmedIds = confirmations.Select(item => item.SubmissionId).ToHashSet();
        var reporterNames = reporters.ToDictionary(item => item.ReporterId, item =>
            string.IsNullOrWhiteSpace(item.FullName) ? "Unnamed reporter" : item.FullName);
        var doorsById = doors.ToDictionary(item => item.BuildingDoorId);

        return submissions.Select(submission =>
        {
            doorsById.TryGetValue(submission.BuildingDoorId, out var door);
            var reporter = submission.ReporterId is { } id && reporterNames.TryGetValue(id, out var name) ? name : "Unknown reporter";
            var dateTime = (submission.ReportDate ?? DateTime.MinValue).Date + (submission.ReportTime ?? TimeSpan.Zero);
            return new AnalyzerReport
            {
                Id = submission.SubmissionId,
                Reporter = reporter,
                Building = door?.BuildingName ?? "Unknown building",
                Door = door is null ? "Unknown door" : $"Door {door.Door}",
                ReportedAt = new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Local)),
                ReportDateText = submission.ReportDate?.ToString("MMM d, yyyy") ?? "Date not provided",
                ReportTimeText = submission.ReportTime is { } time ? DateTime.Today.Add(time).ToString("h:mm tt") : "Time not provided",
                Notes = submission.ReporterNotes ?? string.Empty,
                PhotoUrls = photosBySubmission.TryGetValue(submission.SubmissionId, out var submissionPhotos)
                    ? submissionPhotos
                    : Array.Empty<string>(),
                IsConfirmed = confirmedIds.Contains(submission.SubmissionId)
            };
        }).OrderByDescending(item => item.ReportedAt).ToList();
    }

    public async Task<IReadOnlyList<ReporterBuildingAssignment>> GetReporterAssignmentsAsync(CancellationToken cancellationToken = default)
    {
        var reporters = await database.GetReportersAsync(cancellationToken);
        return reporters.OrderBy(item => item.FirstName).ThenBy(item => item.LastName).Select(reporter =>
            new ReporterBuildingAssignment(
                reporter.ReporterId,
                string.IsNullOrWhiteSpace(reporter.FullName) ? reporter.ReporterId.ToString() : reporter.FullName,
                Reporter.ParseBuildingNames(reporter.AssignedBuildings))).ToList();
    }

    public Task CreateReporterAccountAsync(string firstName, string lastName, string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new ArgumentException("Enter a first name.", nameof(firstName));
        if (string.IsNullOrWhiteSpace(lastName))
            throw new ArgumentException("Enter a last name.", nameof(lastName));
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new ArgumentException("Enter a valid email address.", nameof(email));
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
            throw new ArgumentException("Password must be at least 6 characters.", nameof(password));
        return database.CreateReporterAccountAsync(firstName.Trim(), lastName.Trim(), email.Trim(), password, cancellationToken);
    }

    public async Task AssignReporterBuildingsAsync(Guid reporterId, IEnumerable<string> buildings, CancellationToken cancellationToken = default)
    {
        var serialized = Reporter.SerializeBuildingNames(buildings);
        await database.UpdateReporterBuildingAsync(reporterId, serialized, cancellationToken);
    }

    public async Task<IReadOnlyList<BuildingConfirmationCount>> GetBuildingConfirmationsLast30DaysAsync(CancellationToken cancellationToken = default)
    {
        var since = DateTime.Today.AddDays(-30);
        var submissions = await database.GetBirdStrikeSubmissionsAsync(cancellationToken);
        var confirmations = await database.GetBirdStrikeConfirmationsAsync(cancellationToken);
        var doors = await database.GetBuildingDoorsAsync(cancellationToken);
        var submissionDoors = submissions.ToDictionary(item => item.SubmissionId, item => item.BuildingDoorId);
        var doorNames = doors.ToDictionary(item => item.BuildingDoorId, item => item.BuildingName);
        var counts = confirmations.Where(item => item.EntryDate.Date >= since && item.EntryDate.Date <= DateTime.Today)
            .Where(item => submissionDoors.ContainsKey(item.SubmissionId))
            .GroupBy(item => submissionDoors[item.SubmissionId])
            .ToDictionary(group => group.Key, group => group.Count());

        return doors.GroupBy(item => item.BuildingName).Select(group => new BuildingConfirmationCount(
            group.Key,
            group.Sum(door => counts.GetValueOrDefault(door.BuildingDoorId))))
            .OrderByDescending(item => item.Count).ThenBy(item => item.Building, StringComparer.OrdinalIgnoreCase).ToList();
    }


    public Task ConfirmReportAsync(Guid reportId, CancellationToken cancellationToken = default) =>
        database.ConfirmBirdStrikeSubmissionAsync(reportId, cancellationToken);

    public async Task<IReadOnlyList<BuildingReportCount>> GetBuildingHotspotsAsync(CancellationToken cancellationToken = default)
    {
        var submissions = await database.GetBirdStrikeSubmissionsAsync(cancellationToken);
        var confirmations = await database.GetBirdStrikeConfirmationsAsync(cancellationToken);
        var doors = await database.GetBuildingDoorsAsync(cancellationToken);
        var confirmedIds = confirmations.Select(item => item.SubmissionId).ToHashSet();
        var confirmedSubmissions = submissions.Where(item => confirmedIds.Contains(item.SubmissionId)).ToList();
        var counts = confirmedSubmissions.GroupBy(item => item.BuildingDoorId).ToDictionary(group => group.Key, group => group.Count());
        var located = doors.Where(door => door.Latitude is >= -90 and <= 90 && door.Longitude is >= -180 and <= 180)
            .GroupBy(door => door.BuildingName).Select(group => new
            {
                Name = group.Key,
                Latitude = group.Average(door => door.Latitude!),
                Longitude = group.Average(door => door.Longitude!),
                Count = group.Sum(door => counts.GetValueOrDefault(door.BuildingDoorId))
            }).ToList();
        if (located.Count == 0) return Array.Empty<BuildingReportCount>();
        var minLat = located.Min(item => item.Latitude); var maxLat = located.Max(item => item.Latitude);
        var minLon = located.Min(item => item.Longitude); var maxLon = located.Max(item => item.Longitude);
        const float inset = 0.08f;
        return located.Select(item => new BuildingReportCount(item.Name,
            Normalize(item.Longitude, minLon, maxLon, inset), 1f - Normalize(item.Latitude, minLat, maxLat, inset), item.Count, item.Latitude, item.Longitude)).ToList();
    }


    // Retrieve all unique building names from the database.
    public async Task<IReadOnlyList<string>> GetBuildingsAsync(
        CancellationToken cancellationToken = default)
    {
        var doors = await database.GetBuildingDoorsAsync(cancellationToken);

        return doors
            .Select(door => door.BuildingName)
            .Distinct()
            .OrderBy(name => name)
            .ToList();
    }

    public async Task AddBuildingAsync(string buildingName, string door, double latitude, double longitude, CancellationToken cancellationToken = default)
    {
        // Validate building name.
        if (string.IsNullOrWhiteSpace(buildingName))
            throw new ArgumentException("Building name is required.");

        // Validate door number.
        if (string.IsNullOrWhiteSpace(door))
            throw new ArgumentException("Door number is required.");

        // Validate coordinates.
        if (!double.IsFinite(latitude) || latitude < -90 || latitude > 90)
            throw new ArgumentException("Invalid latitude.");

        if (!double.IsFinite(longitude) || longitude < -180 || longitude > 180)
            throw new ArgumentException("Invalid longitude.");

        // Check whether the building already exists.
        var existingBuildings = await GetBuildingsAsync(cancellationToken);

        if (existingBuildings.Any(name =>
            string.Equals(name.Trim(), buildingName.Trim(),
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Building already exists.");
        }

        // Create a new building with its first door.
        var buildingDoor = new BuildingDoors
        {
            BuildingDoorId = Guid.NewGuid(),
            BuildingName = buildingName.Trim(),
            Door = door.Trim(),
            Latitude = latitude,
            Longitude = longitude
        };

        // Save to Supabase through the database layer.
        await database.AddBuildingDoorAsync(
            buildingDoor, cancellationToken);
    }
    public async Task AddDoorAsync(
    string buildingName,
    string door,
    double latitude,
    double longitude,
    CancellationToken cancellationToken = default)
    {
        // Validate input.
        if (string.IsNullOrWhiteSpace(buildingName))
            throw new ArgumentException("Building name is required.");

        if (string.IsNullOrWhiteSpace(door))
            throw new ArgumentException("Door number is required.");

        if (!double.IsFinite(latitude) || latitude < -90 || latitude > 90)
            throw new ArgumentException("Invalid latitude.");

        if (!double.IsFinite(longitude) || longitude < -180 || longitude > 180)
            throw new ArgumentException("Invalid longitude.");

        var existingDoors = await database.GetBuildingDoorsAsync(
            cancellationToken);

        // Verify that the building exists.
        var building = existingDoors.FirstOrDefault(item =>
            string.Equals(item.BuildingName, buildingName.Trim(),
                StringComparison.OrdinalIgnoreCase));

        if (building is null)
            throw new InvalidOperationException("Building does not exist.");

        // Prevent duplicate doors.
        if (existingDoors.Any(item =>
            string.Equals(item.BuildingName, building.BuildingName,
                StringComparison.OrdinalIgnoreCase) &&
            string.Equals(item.Door, door.Trim(),
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Door already exists.");
        }

        // Create the new door.
        var newDoor = new BuildingDoors
        {
            BuildingDoorId = Guid.NewGuid(),
            BuildingName = building.BuildingName,
            Door = door.Trim(),
            Latitude = latitude,
            Longitude = longitude
        };

        // Save to Supabase.
        await database.AddBuildingDoorAsync(
            newDoor, cancellationToken);
    }
    public async Task<IReadOnlyList<BuildingDoors>> GetDoorsAsync(
        string buildingName,
        CancellationToken cancellationToken = default)
    {
        var doors = await database.GetBuildingDoorsAsync(
            cancellationToken);

        return doors
            .Where(door => string.Equals(
                door.BuildingName,
                buildingName,
                StringComparison.OrdinalIgnoreCase))
            .OrderBy(door => door.Door)
            .ToList();
    }


    public async Task EditDoorAsync(
        Guid doorId,
        string doorNumber,
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default)
    {
        // Validate input.
        if (string.IsNullOrWhiteSpace(doorNumber))
            throw new ArgumentException("Door number is required.");

        if (!double.IsFinite(latitude) || latitude < -90 || latitude > 90)
            throw new ArgumentException("Invalid latitude.");

        if (!double.IsFinite(longitude) || longitude < -180 || longitude > 180)
            throw new ArgumentException("Invalid longitude.");

        var doors = await database.GetBuildingDoorsAsync(
            cancellationToken);

        // Find the existing door.
        var existingDoor = doors.FirstOrDefault(
            door => door.BuildingDoorId == doorId);

        if (existingDoor is null)
            throw new InvalidOperationException("Door not found.");

        // Prevent duplicate door numbers.
        if (doors.Any(door =>
            door.BuildingDoorId != doorId &&
            string.Equals(
                door.BuildingName,
                existingDoor.BuildingName,
                StringComparison.OrdinalIgnoreCase) &&
            string.Equals(
                door.Door,
                doorNumber.Trim(),
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Door already exists.");
        }

        // Update the existing door.
        existingDoor.Door = doorNumber.Trim();
        existingDoor.Latitude = latitude;
        existingDoor.Longitude = longitude;

        await database.UpdateBuildingDoorAsync(
            existingDoor, cancellationToken);
    }

    public async Task EditBuildingAsync(
        string oldBuildingName,
        string newBuildingName,
        CancellationToken cancellationToken = default)
    {
        // Validate building names.
        if (string.IsNullOrWhiteSpace(oldBuildingName))
            throw new ArgumentException("Select a building.");

        if (string.IsNullOrWhiteSpace(newBuildingName))
            throw new ArgumentException("Building name is required.");

        newBuildingName = newBuildingName.Trim();

        var buildings = await GetBuildingsAsync(cancellationToken);

        // Verify that the selected building exists.
        if (!buildings.Contains(oldBuildingName))
            throw new InvalidOperationException("Building not found.");

        // Prevent duplicate building names.
        if (buildings.Any(name =>
            name != oldBuildingName &&
            string.Equals(
                name.Trim(),
                newBuildingName,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                "Building already exists.");
        }

        // Update the building name.
        await database.UpdateBuildingNameAsync(
            oldBuildingName,
            newBuildingName,
            cancellationToken);
    }

    public async Task DeleteBuildingAsync(
        string buildingName,
        CancellationToken cancellationToken = default)
    {
        // Validate building name.
        if (string.IsNullOrWhiteSpace(buildingName))
            throw new ArgumentException("Select a building.");

        var doors = await database.GetBuildingDoorsAsync(
            cancellationToken);

        // Find all doors associated with the building.
        var buildingDoors = doors
            .Where(door => door.BuildingName == buildingName)
            .ToList();

        if (buildingDoors.Count == 0)
            throw new InvalidOperationException(
                "Building not found.");

        // Collect the associated door IDs.
        var doorIds = buildingDoors
            .Select(door => door.BuildingDoorId)
            .ToHashSet();

        var submissions = await database
            .GetBirdStrikeSubmissionsAsync(cancellationToken);

        // Protect existing bird strike reports.
        if (submissions.Any(submission =>
            doorIds.Contains(submission.BuildingDoorId)))
        {
            throw new InvalidOperationException(
                "Cannot delete this building because it has " +
                "associated bird strike reports.");
        }

        // Delete the building and its doors.
        await database.DeleteBuildingAsync(
            buildingName, cancellationToken);
    }
    public async Task DeleteDoorAsync(
        Guid doorId,
        CancellationToken cancellationToken = default)
    {
        var doors = await database.GetBuildingDoorsAsync(
            cancellationToken);

        // Find the selected door.
        var existingDoor = doors.FirstOrDefault(
            door => door.BuildingDoorId == doorId);

        if (existingDoor is null)
            throw new InvalidOperationException("Door not found.");

        // Prevent deleting the last door of a building.
        var doorCount = doors.Count(door =>
            door.BuildingName == existingDoor.BuildingName);

        if (doorCount == 1)
        {
            throw new InvalidOperationException(
                "Cannot delete the last door. " +
                "Use Delete Building instead.");
        }

        var submissions = await database
            .GetBirdStrikeSubmissionsAsync(cancellationToken);

        // Protect existing bird strike reports.
        if (submissions.Any(submission =>
            submission.BuildingDoorId == doorId))
        {
            throw new InvalidOperationException(
                "Cannot delete this door because it has " +
                "associated bird strike reports.");
        }

        // Delete the selected door.
        await database.DeleteBuildingDoorAsync(
            doorId, cancellationToken);
    }
    private static float Normalize(double value, double min, double max, float inset) =>
        max == min ? 0.5f : inset + (float)((value - min) / (max - min)) * (1f - 2f * inset);






}

public sealed record ReporterBuildingAssignment(Guid ReporterId, string Reporter, IReadOnlyList<string> Buildings)
{
    public string BuildingDisplay => Buildings.Count == 0 ? "Unassigned" : string.Join(", ", Buildings);
}
public sealed record BuildingConfirmationCount(string Building, int Count);
