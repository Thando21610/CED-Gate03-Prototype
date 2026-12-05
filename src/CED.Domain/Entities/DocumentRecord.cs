using CED.Domain.Common;

namespace CED.Domain.Entities;

public class DocumentRecord : Entity
{
    private DocumentRecord() { }

    public DocumentRecord(
        Guid submissionId,
        string fileName,
        string contentType,
        long fileSizeBytes,
        string storageKey,
        Guid uploadedByUserId)
    {
        if (submissionId == Guid.Empty)
            throw new ArgumentException("Submission is required.");

        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name is required.");

        if (string.IsNullOrWhiteSpace(contentType))
            throw new ArgumentException("Content type is required.");

        if (fileSizeBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(fileSizeBytes));

        if (string.IsNullOrWhiteSpace(storageKey))
            throw new ArgumentException("Storage key is required.");

        if (uploadedByUserId == Guid.Empty)
            throw new ArgumentException("Uploader is required.");

        SubmissionId = submissionId;
        FileName = fileName.Trim();
        ContentType = contentType.Trim();
        FileSizeBytes = fileSizeBytes;
        StorageKey = storageKey.Trim();
        UploadedByUserId = uploadedByUserId;
    }

    public Guid SubmissionId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long FileSizeBytes { get; private set; }

    public string StorageKey { get; private set; } = string.Empty;

    public Guid UploadedByUserId { get; private set; }

    public bool IsActive { get; private set; } = true;

    public void Deactivate()
    {
        IsActive = false;
        MarkUpdated(DateTimeOffset.UtcNow);
    }
}
