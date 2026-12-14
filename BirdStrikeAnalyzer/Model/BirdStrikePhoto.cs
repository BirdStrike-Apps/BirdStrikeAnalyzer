using Supabase.Postgrest.Attributes;

namespace BirdStrikeAnalyzer.Model;

/// <summary>Photo metadata associated with a reporter submission.</summary>
[Table("photos")]
public sealed class BirdStrikePhoto : ObservableBaseModel
{
    [PrimaryKey("photo_id")] public Guid PhotoId { get; set; }
    [Column("submission_id")] public Guid SubmissionId { get; set; }
    [Column("photo_source")] public string PhotoSource { get; set; } = string.Empty;
    [Column("bytes")] public long? Bytes { get; set; }
    [Column("content_type")] public string? ContentType { get; set; }
}
