using Supabase;

namespace BirdStrikeAnalyzer.Model;

/// <summary>
/// Supabase-backed data access. This service is registered as a singleton so the same client,
/// current user, and refreshed auth session are shared by every page for the app lifetime.
/// </summary>
public sealed class Database : IDatabase
{
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private Client? _client;

    public bool IsAuthenticated => _client?.Auth.CurrentSession is not null;
    public string? AuthenticatedRole =>
        _client?.Auth.CurrentUser?.AppMetadata is { } metadata &&
        metadata.TryGetValue("role", out var role) ? role?.ToString() : null;

    public async Task<IReadOnlyList<BirdStrikeSubmission>> GetBirdStrikeSubmissionsAsync(CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        var response = await client.From<BirdStrikeSubmission>().Get(cancellationToken);
        return response.Models;
    }

    public async Task<IReadOnlyList<BuildingDoors>> GetBuildingDoorsAsync(CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        var response = await client.From<BuildingDoors>().Get(cancellationToken);
        return response.Models;
    }


    // Insert a new building and door into Supabase.
    public async Task AddBuildingDoorAsync(
        BuildingDoors buildingDoor,
        CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);

        await client.From<BuildingDoors>()
            .Insert(buildingDoor, cancellationToken: cancellationToken);
    }
    // Update an existing door in Supabase.
    public async Task UpdateBuildingDoorAsync(
        BuildingDoors buildingDoor,
        CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);

        await client.From<BuildingDoors>()
            .Where(door => door.BuildingDoorId == buildingDoor.BuildingDoorId)
            .Set(door => door.Door, buildingDoor.Door)
            .Set(door => door.Latitude, buildingDoor.Latitude)
            .Set(door => door.Longitude, buildingDoor.Longitude)
            .Update(cancellationToken: cancellationToken);
    }
    // Update the name of an existing building.
    public async Task UpdateBuildingNameAsync(
        string oldBuildingName,
        string newBuildingName,
        CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);

        await client.From<BuildingDoors>()
            .Where(b => b.BuildingName == oldBuildingName)
            .Set(b => b.BuildingName, newBuildingName)
            .Update(cancellationToken: cancellationToken);
    }

    // Delete a building and all its associated doors.
    public async Task DeleteBuildingAsync(
        string buildingName,
        CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);

        await client.From<BuildingDoors>()
            .Where(b => b.BuildingName == buildingName)
            .Delete(cancellationToken: cancellationToken);
    }

    // Delete a specific door using its unique ID.
    public async Task DeleteBuildingDoorAsync(
        Guid buildingDoorId,
        CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);

        await client.From<BuildingDoors>()
            .Where(d => d.BuildingDoorId == buildingDoorId)
            .Delete(cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<BirdStrikeConfirmation>> GetBirdStrikeConfirmationsAsync(CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        var response = await client.From<BirdStrikeConfirmation>().Get(cancellationToken);
        return response.Models;
    }

    public async Task<IReadOnlyList<BirdStrikePhoto>> GetBirdStrikePhotosAsync(CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        var response = await client.From<BirdStrikePhoto>().Get(cancellationToken);
        return response.Models;
    }

    public async Task<string> CreatePhotoUrlAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("The photo record does not contain a storage path.", nameof(storagePath));

        // Some reporter versions store a full Supabase object URL in photo_source;
        // newer versions may store only the object path. Accept both formats.
        var source = storagePath.Trim();
        if (Uri.TryCreate(source, UriKind.Absolute, out var sourceUri) &&
            (sourceUri.Scheme == Uri.UriSchemeHttps || sourceUri.Scheme == Uri.UriSchemeHttp))
        {
            var marker = "/storage/v1/object/";
            var objectIndex = sourceUri.AbsolutePath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (objectIndex < 0)
                return source; // A complete external/public image URL can be loaded directly.

            var objectPart = sourceUri.AbsolutePath[(objectIndex + marker.Length)..];
            var segments = objectPart.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length < 2 || !string.Equals(segments[0], "public", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(segments[0], "sign", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(segments[0], "authenticated", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The photo URL is not a recognized Supabase Storage object URL.");

            // A public or already-signed URL is directly usable. For an object URL
            // from this project's private bucket, extract its object path and sign it.
            if (segments[0].Equals("sign", StringComparison.OrdinalIgnoreCase) ||
                segments[0].Equals("public", StringComparison.OrdinalIgnoreCase))
                return source;

            source = string.Join('/', segments.Skip(2).Select(Uri.UnescapeDataString));
        }

        const string bucket = "EntryPhotos";
        source = source.TrimStart('/');
        if (source.StartsWith(bucket + "/", StringComparison.OrdinalIgnoreCase))
            source = source[(bucket.Length + 1)..];

        if (string.IsNullOrWhiteSpace(source))
            throw new InvalidOperationException("The photo record contains an empty Storage object path.");

        var client = await GetClientAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return await client.Storage.From(bucket).CreateSignedUrl(source, 3600);
    }

    public async Task<IReadOnlyList<Reporter>> GetReportersAsync(CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        var response = await client.From<Reporter>().Get(cancellationToken);
        return response.Models;
    }

    public async Task CreateReporterAccountAsync(string firstName, string lastName, string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Email and password are required.");

        cancellationToken.ThrowIfCancellationRequested();
        var authClient = new Client(SupabaseSettings.ProjectUrl, SupabaseSettings.PublishableKey,
            new SupabaseOptions { AutoRefreshToken = false, AutoConnectRealtime = false });
        try
        {
            await authClient.InitializeAsync();
        }
        catch (Exception ex)
        {
            LogReporterCreationFailure("auth client initialization", ex, email);
            throw;
        }

        // Keep account authentication separate from the app's analyst session.
        Supabase.Gotrue.Session? session;
        try
        {
            session = await authClient.Auth.SignUp(email.Trim(), password);
        }
        catch (Exception ex)
        {
            if (!IsAlreadyRegistered(ex))
            {
                LogReporterCreationFailure("account signup", ex, email);
                throw;
            }

            try
            {
                session = await authClient.Auth.SignIn(email.Trim(), password);
            }
            catch (Exception signInException)
            {
                LogReporterCreationFailure("existing account sign-in", signInException, email);
                throw;
            }
        }

        // For an existing confirmed address, Supabase signup can return an
        // obfuscated user with an empty identities list. Sign in to get the real ID.
        if (session?.User?.Identities is { Count: 0 })
        {
            try
            {
                session = await authClient.Auth.SignIn(email.Trim(), password);
            }
            catch (Exception ex)
            {
                LogReporterCreationFailure("existing account sign-in", ex, email);
                throw;
            }
        }

        var userId = session?.User?.Id ?? authClient.Auth.CurrentUser?.Id;
        if (!Guid.TryParse(userId, out var reporterId))
        {
            System.Diagnostics.Debug.WriteLine(
                $"Reporter creation failed at user id: signup returned a session user={session?.User is not null}, current user={authClient.Auth.CurrentUser is not null}.");
            throw new InvalidOperationException("Supabase created no usable user session. Check whether email confirmation is enabled; the reporter row could not be created without that user's authenticated ID.");
        }

        var reporter = new Reporter
        {
            ReporterId = reporterId,
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            AssignedBuildings = null
        };
        // Use the signed-in analyst session for the profile insert. This also works
        // when signup requires email confirmation and has no reporter session yet.
        try
        {
            var analystClient = await GetClientAsync(cancellationToken);
            var existing = await analystClient.From<Reporter>()
                .Where(item => item.ReporterId == reporterId)
                .Get(cancellationToken);
            if (existing.Models.Count > 0)
                throw new InvalidOperationException("Reporter profile already exists for this account.");

            await analystClient.From<Reporter>().Insert(reporter, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            LogReporterCreationFailure("reporter profile insert", ex, email);
            throw;
        }
    }

    private static bool IsAlreadyRegistered(Exception exception) =>
        exception.Message.Contains("already registered", StringComparison.OrdinalIgnoreCase) ||
        exception.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase);

    private static void LogReporterCreationFailure(string stage, Exception exception, string email)
    {
        var safeMessage = exception.Message.Replace(email, "[email]", StringComparison.OrdinalIgnoreCase);
        System.Diagnostics.Debug.WriteLine(
            $"Reporter creation failed at {stage} ({exception.GetType().Name}): {safeMessage}");
    }

    public async Task UpdateReporterBuildingAsync(Guid reporterId, string? building, CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        await client.From<Reporter>()
            .Where(reporter => reporter.ReporterId == reporterId)
            .Set(reporter => reporter.AssignedBuildings, building)
            .Update(cancellationToken: cancellationToken);
    }

    public async Task ConfirmBirdStrikeSubmissionAsync(Guid submissionId, CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        var existing = await client.From<BirdStrikeConfirmation>()
            .Where(confirmation => confirmation.SubmissionId == submissionId)
            .Get(cancellationToken);
        if (existing.Models.Count > 0) return;

        await client.From<BirdStrikeConfirmation>().Insert(new BirdStrikeConfirmation
        {
            SubmissionId = submissionId,
            EntryDate = DateTime.Today,
            EntryTime = DateTime.Now.TimeOfDay,
            EntryConfirmed = true
        }, cancellationToken: cancellationToken);
    }

    public async Task SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        await client.Auth.SignIn(email, password);
    }

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        if (_client is null) return;
        cancellationToken.ThrowIfCancellationRequested();
        await _client.Auth.SignOut();
    }

    private async Task<Client> GetClientAsync(CancellationToken cancellationToken)
    {
        if (_client is not null) return _client;
        if (SupabaseSettings.ProjectUrl.Contains("YOUR_PROJECT_REF", StringComparison.Ordinal) ||
            SupabaseSettings.PublishableKey.Contains("YOUR_SUPABASE", StringComparison.Ordinal))
            throw new InvalidOperationException("Set the Supabase publishable key in Model/SupabaseSettings.cs.");

        await _initializationLock.WaitAsync(cancellationToken);
        try
        {
            if (_client is null)
            {
                var client = new Client(SupabaseSettings.ProjectUrl, SupabaseSettings.PublishableKey,
                    new SupabaseOptions { AutoRefreshToken = true, AutoConnectRealtime = false });
                await client.InitializeAsync();
                _client = client;
            }
            return _client;
        }
        finally
        {
            _initializationLock.Release();
        }
    }
}
