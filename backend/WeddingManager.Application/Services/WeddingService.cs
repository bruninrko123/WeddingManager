using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Entities;
using WeddingManager.Application.Exceptions;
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
        private readonly IUserRepository _userRepository;
        private readonly IRequestDiagnostics _diagnostics;

        public WeddingService(
            IWeddingRepository weddingRepository,
            IWeddingUserRepository weddingUserRepository,
            IUserRepository userRepository,
            IRequestDiagnostics diagnostics)
        {
            _weddingRepository = weddingRepository;
            _weddingUserRepository = weddingUserRepository;
            _userRepository = userRepository;
            _diagnostics = diagnostics;
        }

        /// <summary>
        /// Creates a wedding and atomically assigns <paramref name="creatorUserId"/> as its <see cref="Domain.Enums.WeddingRole.Owner"/>.
        /// </summary>
        public async Task<Guid> CreateWeddingAsync(CreateWeddingDto createWeddingDto, Guid creatorUserId)
        {
            string defaultLanguage;
            if (!string.IsNullOrWhiteSpace(createWeddingDto.DefaultLanguage))
            {
                defaultLanguage = SupportedLanguages.TryNormalize(createWeddingDto.DefaultLanguage)
                    ?? throw new ValidationException("Unsupported language.");
            }
            else
            {
                var creator = await _userRepository.GetByIdAsync(creatorUserId);
                defaultLanguage = SupportedLanguages.NormalizeOrDefault(creator?.PreferredLanguage);
            }

            var wedding = new Wedding
            {
                Id = Guid.NewGuid(),
                Name = createWeddingDto.Name,
                WeddingDate = createWeddingDto.WeddingDate,
                Location = createWeddingDto.Location,
                DefaultLanguage = defaultLanguage
            };

            await ExecuteDatabaseOperationAsync(
                wedding.Id,
                "CreateWedding",
                "Persisting wedding and owner membership.",
                () => _weddingRepository.AddWithOwnerAsync(wedding, creatorUserId),
                ownerUserId: creatorUserId);

            return wedding.Id;
        }

        /// <summary>
        /// Retrieves a wedding by ID.
        /// </summary>
        public async Task<Wedding?> GetWeddingByIdAsync(Guid id)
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
                DefaultLanguage = SupportedLanguages.NormalizeOrDefault(wedding.DefaultLanguage),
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
                DefaultLanguage = SupportedLanguages.NormalizeOrDefault(item.Wedding.DefaultLanguage),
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
                throw new NotFoundException("Wedding not found.");
            }

            wedding.Name = updateWeddingDto.Name;
            wedding.WeddingDate = updateWeddingDto.WeddingDate;
            wedding.Location = updateWeddingDto.Location;

            var changedFields = new List<string>
            {
                nameof(Wedding.Name),
                nameof(Wedding.WeddingDate),
                nameof(Wedding.Location)
            };

            if (!string.IsNullOrWhiteSpace(updateWeddingDto.DefaultLanguage))
            {
                var normalizedLanguage = SupportedLanguages.TryNormalize(updateWeddingDto.DefaultLanguage)
                    ?? throw new ValidationException("Unsupported language.");

                if (!string.Equals(wedding.DefaultLanguage, normalizedLanguage, StringComparison.Ordinal))
                {
                    wedding.DefaultLanguage = normalizedLanguage;
                    changedFields.Add(nameof(Wedding.DefaultLanguage));
                }
            }

            await ExecuteDatabaseOperationAsync(
                wedding.Id,
                "UpdateWedding",
                "Updating wedding metadata.",
                () => _weddingRepository.UpdateAsync(wedding),
                changedFields: changedFields.ToArray());
        }

        /// <summary>
        /// Permanently deletes a wedding.
        /// </summary>
        public async Task DeleteWeddingAsync(Guid id)
        {
            var wedding = await _weddingRepository.GetByIdAsync(id);

            if (wedding == null)
            {
                throw new NotFoundException("Wedding not found.");
            }

            await ExecuteDatabaseOperationAsync(
                wedding.Id,
                "DeleteWedding",
                "Deleting wedding record.",
                () => _weddingRepository.DeleteAsync(wedding));
        }

        private async Task ExecuteDatabaseOperationAsync(
            Guid weddingId,
            string operation,
            string description,
            Func<Task> action,
            Guid? ownerUserId = null,
            string[]? changedFields = null)
        {
            _diagnostics.Record(
                "DatabaseSaveStarted",
                description,
                new
                {
                    entity = "Wedding",
                    entityId = weddingId,
                    ownerUserId,
                    operation,
                    changedFields,
                    transactionStatus = "Pending"
                });

            try
            {
                await action();
                _diagnostics.Record(
                    "DatabaseSaveCompleted",
                    $"{operation} committed.",
                    new
                    {
                        entity = "Wedding",
                        entityId = weddingId,
                        ownerUserId,
                        operation,
                        changedFields,
                        transactionStatus = "Committed"
                    });
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "DatabaseSaveFailed",
                    $"{operation} failed.",
                    new
                    {
                        entity = "Wedding",
                        entityId = weddingId,
                        ownerUserId,
                        operation,
                        changedFields,
                        transactionStatus = "RolledBack",
                        exceptionType = ex.GetType().Name
                    });
                throw;
            }
        }

    }
}