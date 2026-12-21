
namespace EcommerceAPI.Services.Interfaces
{
    public interface IBlobStorageService
    {
        Task UploadImageAsync(
            Stream imageStream,
            string blobName,
            string contentType,
            CancellationToken cancellationToken = default);

        Task<string?> GetImageSasUrlAsync(
            string blobName,
            CancellationToken cancellationToken = default);

        Task DeleteImageAsync(
            string blobName,
            CancellationToken cancellationToken = default);
    }
}
