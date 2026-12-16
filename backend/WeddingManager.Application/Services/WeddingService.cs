using WeddingManager.Domain.Entities;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.DTOs;



namespace WeddingManager.Application.Services
{
    /// <summary>
    /// Coordinates wedding lifecycle operations and user-scoped wedding queries.
    /// </summary>
    public class WeddingService
    {
        private readonly IWeddingRepository _weddingRepository;
        private readonly IWeddingUserRepository _weddingUserRepository;

        public WeddingService(IWeddingRepository weddingRepository, IWeddingUserRepository weddingUserRepository)
        {
            _weddingRepository = weddingRepository;
            _weddingUserRepository = weddingUserRepository;
        }

        /// <summary>
        /// Creates a wedding and atomically assigns <paramref name="creatorUserId"/> as its <see cref="Domain.Enums.WeddingRole.Owner"/>.
        /// </summary>
        public async Task<Guid> CreateWeddingAsync(CreateWeddingDto createWeddingDto, Guid creatorUserId)
        {
            var wedding = new Wedding
            {
                Id = Guid.NewGuid(),
                Name = createWeddingDto.Name,
                WeddingDate = createWeddingDto.WeddingDate,
                Location = createWeddingDto.Location
            };

            await _weddingRepository.AddWithOwnerAsync(wedding, creatorUserId);

            return wedding.Id;
        }

        /// <summary>
        /// Retrieves a wedding by ID.
        /// </summary>
        public async Task<Wedding> GetWeddingByIdAsync(Guid id)
        {
            return await _weddingRepository.GetByIdAsync(id);
        }

        /// <summary>
        /// Loads a wedding together with the requesting user's role, or null if inaccessible.
        /// </summary>
        public async Task<WeddingResponseDto?> GetWeddingWithRoleAsync(Guid weddingId, Guid userId)
        {
            var wedding = await _weddingRepository.GetByIdAsync(weddingId);
            if (wedding == null)
            {
                return null;
            }

            var membership = await _weddingUserRepository.GetMembershipAsync(userId, weddingId);
            if (membership == null)
            {
                return null;
            }

            return new WeddingResponseDto
            {
                Id = wedding.Id,
                Name = wedding.Name,
                WeddingDate = wedding.WeddingDate,
                Location = wedding.Location,
                CurrentUserRole = membership.Role
            };
        }

        /// <summary>
        /// Retrieves all weddings without user filtering.
        /// </summary>
        public async Task<IEnumerable<Wedding>> GetAllWeddingsAsync()
        {
            return await _weddingRepository.GetAllAsync();
        }

        /// <summary>
        /// Lists all weddings the specified user belongs to, including their role in each.
        /// </summary>
        public async Task<IEnumerable<WeddingResponseDto>> GetAllWeddingsForUserAsync(Guid userId)
        {
            var weddingsWithRoles = await _weddingRepository.GetAllByUserIdAsync(userId);
            return weddingsWithRoles.Select(item => new WeddingResponseDto
            {
                Id = item.Wedding.Id,
                Name = item.Wedding.Name,
                WeddingDate = item.Wedding.WeddingDate,
                Location = item.Wedding.Location,
                CurrentUserRole = item.Role
            });
        }

        /// <summary>
        /// Updates a wedding's core metadata.
        /// </summary>
        public async Task UpdateWeddingAsync(Guid id, UpdateWeddingDto updateWeddingDto)
        {
            var wedding = await _weddingRepository.GetByIdAsync(id);

            if (wedding == null)
            {
                throw new KeyNotFoundException("Wedding not found");
            }

            wedding.Name = updateWeddingDto.Name;
            wedding.WeddingDate = updateWeddingDto.WeddingDate;
            wedding.Location = updateWeddingDto.Location;

            await _weddingRepository.UpdateAsync(wedding);
        }

        /// <summary>
        /// Permanently deletes a wedding.
        /// </summary>
        public async Task DeleteWeddingAsync(Guid id)
        {
            var wedding = await _weddingRepository.GetByIdAsync(id);

            if (wedding == null)
            {
                throw new KeyNotFoundException("Wedding not found");
            }

            await _weddingRepository.DeleteAsync(wedding);
        }

    }
}