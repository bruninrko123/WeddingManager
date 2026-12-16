using Amazon.S3;
using Amazon.S3.Model;
using WeddingManager.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using WeddingManager.Application.DTOs;

namespace WeddingManager.Infraestructure.Storage
{
    /// <summary>
    /// AWS S3 implementation of <see cref="IFileStorage"/> backed by the configured <c>AWS:BucketName</c>.
    /// </summary>
    public class S3FileStorage : IFileStorage
    {
        private readonly IAmazonS3 _s3client;
        private readonly string _bucketName;

        public S3FileStorage(IAmazonS3 s3client, IConfiguration configuration)
        {
            _s3client = s3client;
            _bucketName = configuration["AWS:BucketName"]
                ?? throw new InvalidOperationException("AWS BucketName is not configured");
        }

        /// <inheritdoc />
        public async Task<string> UploadAsync(Stream file, string key, string contentType)
        {


            var request = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
                InputStream = file,
                ContentType = contentType,


            };

            await _s3client.PutObjectAsync(request);

            return key;
        }

        /// <inheritdoc />
        public async Task<string> UpdateAsync(Stream file, string key, string contentType)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("Key cannot be null or empty.", nameof(key));
            }
            
            var request = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
                InputStream = file,
                ContentType = contentType,
            };

            await _s3client.PutObjectAsync(request);

            return key;
        }

        /// <inheritdoc />
        public async Task DeleteAsync(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("Key cannot be null or empty.", nameof(key));
            }
            var request = new DeleteObjectRequest
            {
                BucketName = _bucketName,
                Key = key
            };

            await _s3client.DeleteObjectAsync(request);
        }

        /// <inheritdoc />
        public async Task<StoredFile> DownloadAsync(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("Key cannot be null or empty.", nameof(key));
            }

            var request = new GetObjectRequest
            {
                BucketName = _bucketName,
                Key = key
            };

            using var response = await _s3client.GetObjectAsync(request);
            // Buffer into a rewound MemoryStream so the caller can read after GetObjectResponse is disposed.
            var memoryStream = new MemoryStream();
            await response.ResponseStream.CopyToAsync(memoryStream);
            memoryStream.Position = 0;

            return new StoredFile
            {
                Content = memoryStream,
                ContentType = response.Headers.ContentType
            };
        }
        
    }
}