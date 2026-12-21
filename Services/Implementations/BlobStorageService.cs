
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using EcommerceAPI.Services.Interfaces;

namespace EcommerceAPI.Services.Implementations
{
    public class BlobStorageService : IBlobStorageService
    {
        private readonly BlobServiceClient _blobServiceClient;
        private readonly BlobContainerClient _containerClient;

        public BlobStorageService(
            BlobServiceClient blobServiceClient,
            IConfiguration configuration)
        {
            _blobServiceClient = blobServiceClient;

            var containerName =
                configuration["AzureStorage:ContainerName"]
                ?? throw new InvalidOperationException(
                    "Azure Storage container name is missing.");

            _containerClient =
                _blobServiceClient.GetBlobContainerClient(containerName);
        }

        public async Task UploadImageAsync(
            Stream imageStream,
            string blobName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            var blobClient = _containerClient.GetBlobClient(blobName);

            // Upload or replace the existing image.
            await blobClient.UploadAsync(
                imageStream,
                overwrite: true,
                cancellationToken);

            // Set the correct content type for browser display.
            await blobClient.SetHttpHeadersAsync(
                new BlobHttpHeaders
                {
                    ContentType = contentType
                },
                cancellationToken: cancellationToken);
        }

        public async Task<string?> GetImageSasUrlAsync(
            string blobName,
            CancellationToken cancellationToken = default)
        {
            var blobClient =
                _containerClient.GetBlobClient(blobName);

            var exists = await blobClient.ExistsAsync(
                cancellationToken);

            if (!exists.Value)
                return null;

            var now = DateTimeOffset.UtcNow;
            var sasExpiry = now.AddMinutes(15);

            // Obtain a user delegation key using Entra ID.
            var delegationKeyResponse =
                await _blobServiceClient.GetUserDelegationKeyAsync(
                    now.AddMinutes(-5),
                    sasExpiry,
                    cancellationToken);

            var delegationKey = delegationKeyResponse.Value;

            var sasBuilder = new BlobSasBuilder
            {
                BlobContainerName = _containerClient.Name,
                BlobName = blobName,
                Resource = "b",
                StartsOn = now.AddMinutes(-5),
                ExpiresOn = sasExpiry
            };

            sasBuilder.SetPermissions(BlobSasPermissions.Read);

            var sasUri = blobClient.GenerateUserDelegationSasUri(
                sasBuilder,
                delegationKey);

            return sasUri.ToString();
        }

        public async Task DeleteImageAsync(
            string blobName,
            CancellationToken cancellationToken = default)
        {
            var blobClient =
                _containerClient.GetBlobClient(blobName);

            await blobClient.DeleteIfExistsAsync(
                cancellationToken: cancellationToken);
        }
    }
}
