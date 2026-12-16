namespace WeddingManager.Domain.Enums;

/// <summary>
/// Per-wedding membership roles ordered from highest privilege (<see cref="Owner"/>) to lowest (<see cref="Member"/>).
/// </summary>
// Numeric values are used directly when sorting wedding members by hierarchy.
public enum WeddingRole
{
    Owner = 1,
    Partner = 2,
    Planner = 3,
    Member = 4
}
