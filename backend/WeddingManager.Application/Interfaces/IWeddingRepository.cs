using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.Interfaces
{
    /// <summary>
    /// Persistence operations for <see cref="Wedding"/> aggregates.
    /// </summary>
    public interface IWeddingRepository
    {
        /// <summary>
        /// Persists a wedding without creating a membership row.
        /// </summary>
        Task<Wedding> AddAsync(Wedding wedding);

        /// <summary>
        /// Atomically persists a new wedding together with its creator's <see cref="WeddingRole.Owner"/> membership.
        /// </summary>
        Task<Wedding> AddWithOwnerAsync(Wedding wedding, Guid ownerUserId);

        /// <summary>
        /// Finds a wedding by ID.
        /// </summary>
        Task<Wedding?> GetByIdAsync(Guid id);

        /// <summary>
        /// Finds a wedding by its active or stored shareable invite link code.
        /// </summary>
        Task<Wedding?> GetByShareLinkCodeAsync(string code);

        /// <summary>
        /// Retrieves all weddings across the system.
        /// </summary>
        Task<IEnumerable<Wedding>> GetAllAsync();

        /// <summary>
        /// Retrieves all weddings a user belongs to along with their assigned role in each.
        /// </summary>
        Task<IEnumerable<(Wedding Wedding, WeddingRole Role)>> GetAllByUserIdAsync(Guid userId);

        /// <summary>
        /// Updates an existing wedding.
        /// </summary>
        Task<Wedding> UpdateAsync(Wedding wedding);

        /// <summary>
        /// Permanently deletes a wedding and its cascade-configured dependents.
        /// </summary>
        Task DeleteAsync(Wedding wedding);
    }

    
}
