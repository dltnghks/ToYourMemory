public sealed class SaveResult
{
    public bool Success { get; }

    public string Message { get; }

    public string SlotId { get; }

    public bool UsedBackup { get; }

    public SaveResult(bool success, string message, string slotId = null, bool usedBackup = false)
    {
        Success = success;
        Message = message;
        SlotId = slotId;
        UsedBackup = usedBackup;
    }
}
