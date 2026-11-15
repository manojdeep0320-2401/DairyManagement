namespace DairyManagement.Data.Operations;

public sealed class OperationalOperationException(string message, bool isConflict = false) : Exception(message)
{
    public bool IsConflict { get; } = isConflict;
}
