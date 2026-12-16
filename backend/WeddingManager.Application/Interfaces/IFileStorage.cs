using WeddingManager.Domain.Entities;
using WeddingManager.Application.DTOs;

namespace WeddingManager.Application.Interfaces
{
    /// <summary>
    /// Abstraction over binary object storage (e.g., AWS S3) for wedding images and supplier documents.
    /// </summary>
    public interface IFileStorage
    {
        /// <summary>
        /// Uploads a stream under the given storage <paramref name="key"/> and returns the stored key.
        /// </summary>
        Task<string> UploadAsync(Stream file, string key, string contentType);

        /// <summary>
        /// Overwrites an existing object at <paramref name="key"/>.
        /// </summary>
        Task<string> UpdateAsync(Stream file, string key, string contentType);

        /// <summary>
        /// Permanently removes the object at <paramref name="key"/> from storage.
        /// </summary>
        Task DeleteAsync(string key);

        /// <summary>
        /// Downloads the object at <paramref name="key"/> into memory along with its content type.
        /// </summary>
        Task<StoredFile> DownloadAsync(string key);

        
    }
}