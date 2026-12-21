using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceAPI.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    [Authorize]
    public class BlobTestController : ControllerBase
    {
        private readonly BlobServiceClient _blobServiceClient;

        public BlobTestController(
            BlobServiceClient blobServiceClient)
        {
            _blobServiceClient = blobServiceClient;
        }

        [HttpGet("connection")]
        public async Task<IActionResult> TestConnection()
        {
            var containerName = "product-images";

            var containerClient =
                _blobServiceClient.GetBlobContainerClient(
                    containerName);

            var exists = await containerClient.ExistsAsync();

            return Ok(new
            {
                Message = "Azure Blob Storage connection successful.",
                ContainerName = containerName,
                ContainerExists = exists.Value
            });
        }
    }
}