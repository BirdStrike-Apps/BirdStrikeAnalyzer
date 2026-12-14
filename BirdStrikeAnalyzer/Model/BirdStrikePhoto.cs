using Supabase.Postgrest.Attributes;

namespace BirdStrikeAnalyzer.Model;

/// <summary>
/// Maps the photo metadata written by the Reporter app to public.photos.
/// The Reporter app stores the ready-to-display public Storage URL in photo_url.
/// </summary>
[Table("photos")]
public sealed class BirdStrikePhoto : ObservableBaseModel
{
    [PrimaryKey("photo_id")]
    [Column("photo_id")]
    public Guid PhotoId { get; set; }

    [Column("submission_id")]
    public Guid SubmissionId { get; set; }

    [Column("photo_url")]
    public string PhotoUrl { get; set; } = string.Empty;
}
