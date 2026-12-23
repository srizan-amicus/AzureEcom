
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Asp.Versioning;
using EcommerceAPI.DTOs;
using EcommerceAPI.DTOs.Inventory;
using EcommerceAPI.Events;
using EcommerceAPI.Models;
using EcommerceAPI.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web;

namespace EcommerceAPI.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    [ApiVersion("1.0")]
    public class ProductsController : ControllerBase
    {
        private readonly IProductService _productService;
        private readonly IBlobStorageService _blobStorageService;
        private readonly IEventPublisher _eventPublisher;
        private readonly IWebHostEnvironment _environment;

        public ProductsController(
            IProductService productService,
            IBlobStorageService blobStorageService,
            IEventPublisher eventPublisher,
            IWebHostEnvironment environment)
        {
            _productService = productService;
            _blobStorageService = blobStorageService;
            _eventPublisher = eventPublisher;
            _environment = environment;
        }

        // Get all products - public
        [HttpGet]
        public async Task<ActionResult<List<ProductDto>>> GetProducts(
            CancellationToken cancellationToken)
        {
            var products =
                await _productService.GetAllAsync(
                    0,
                    cancellationToken);

            var json =
                JsonSerializer.Serialize(products);

            var hash =
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(json));

            var etagValue =
                Convert.ToHexString(hash);

            var etag = $"\"{etagValue}\"";

            var clientEtag =
                Request.Headers.IfNoneMatch.ToString();

            if (clientEtag == etag)
            {
                return StatusCode(
                    StatusCodes.Status304NotModified);
            }

            Response.Headers.ETag = etag;

            return Ok(products);
        }

        // Get single product - public
        [HttpGet("{id}")]
        public async Task<ActionResult<ProductDto>> GetProduct(
            int id,
            CancellationToken cancellationToken)
        {
            var product =
                await _productService.GetByIdAsync(
                    id,
                    cancellationToken);

            if (product == null)
            {
                return NotFound();
            }

            return Ok(product);
        }

        // Search products - public
        [HttpGet("search")]
        public async Task<ActionResult<List<ProductPagedResponseDto>>> SearchProducts(
            [FromQuery] ProductQueryDto query,
            CancellationToken cancellationToken)
        {
            var products =
                await _productService.SearchAsync(
                    query,
                    cancellationToken);

            return Ok(products);
        }

        // Create product - Admin only
        [Authorize(Policy = "CanManageProducts")]
        [HttpPost]
        public async Task<IActionResult> Create(
            Product product,
            CancellationToken cancellationToken)
        {
            var id =
                await _productService.CreateAsync(
                    product,
                    cancellationToken);

            // Publish event after successful database persistence.
            await PublishProductCreatedEventAsync(
                id,
                product.Name,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetProduct),
                new { id },
                new { ProductId = id });
        }

        // Temporary db independent event testing endpoint.
        // Available only in the Development environment.
        [Authorize]
        [HttpPost("test-product-created")]
        public async Task<IActionResult> TestProductCreated(
            [FromQuery] int productId,
            [FromQuery] string productName,
            CancellationToken cancellationToken)
        {
            if (!_environment.IsDevelopment())
            {
                return NotFound();
            }

            if (productId <= 0 ||
                string.IsNullOrWhiteSpace(productName))
            {
                return BadRequest(
                    "A valid product ID and name are required.");
            }

            await PublishProductCreatedEventAsync(
                productId,
                productName,
                cancellationToken);

            return Ok(new
            {
                Message = "Test ProductCreated event published successfully.",
                ProductId = productId,
                ProductName = productName,
                DatabasePersisted = false
            });
        }

        // Reusable ProductCreated event publishing logic.
        private async Task PublishProductCreatedEventAsync(
            int productId,
            string productName,
            CancellationToken cancellationToken)
        {
            var productCreatedEvent = new ProductCreatedEvent(
                productId,
                productName,
                DateTimeOffset.UtcNow);

            await _eventPublisher.PublishAsync(
                productCreatedEvent,
                productId.ToString(
                    System.Globalization.CultureInfo.InvariantCulture),
                cancellationToken);
        }

        // Update product - Admin only
        [Authorize(Policy = "CanManageProducts")]
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(
            int id,
            Product product,
            CancellationToken cancellationToken)
        {
            var updated =
                await _productService.UpdateAsync(
                    id,
                    product,
                    cancellationToken);

            if (!updated)
            {
                return NotFound();
            }

            return NoContent();
        }

        // Delete product - Admin only
        [Authorize(Policy = "CanManageProducts")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(
            int id,
            CancellationToken cancellationToken)
        {
            var deleted =
                await _productService.DeleteAsync(
                    id,
                    cancellationToken);

            if (!deleted)
            {
                return NotFound();
            }

            return NoContent();
        }

        // Test exception handling
        [HttpGet("test-error")]
        public IActionResult TestError()
        {
            throw new Exception("This is a test exception.");
        }

        // Upload product image - Admin only
        //[Authorize(Policy = "CanManageProducts")]
        [HttpPost("{id}/image")]
        public async Task<IActionResult> UploadImage(
            int id,
            IFormFile file,
            CancellationToken cancellationToken)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest("No file uploaded.");
            }

            var allowedExtensions =
                new[] { ".jpg", ".jpeg", ".png", ".webp" };

            var extension =
                Path.GetExtension(file.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(extension))
            {
                return BadRequest(
                    "Only JPG, PNG, and WEBP images are allowed.");
            }

            const long maxFileSize = 5 * 1024 * 1024;

            if (file.Length > maxFileSize)
            {
                return BadRequest(
                    "File size cannot exceed 5 MB.");
            }

            var blobName = $"products/{id}/image";

            var contentType = extension switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "application/octet-stream"
            };

            await using var stream = file.OpenReadStream();

            await _blobStorageService.UploadImageAsync(
                stream,
                blobName,
                contentType,
                cancellationToken);

            return Ok(new
            {
                Message = "Image uploaded successfully to Azure Blob Storage.",
                ProductId = id,
                BlobName = blobName
            });
        }

        // Update stock - Admin only
        [Authorize(Policy = "CanManageProducts")]
        [HttpPut("{id}/stock")]
        public async Task<IActionResult> UpdateStock(
            int id,
            [FromBody] UpdateStockDto dto,
            CancellationToken cancellationToken)
        {
            var inventory =
                await _productService.UpdateStockAsync(
                    id,
                    dto.Quantity,
                    cancellationToken);

            if (inventory == null)
            {
                return NotFound("Product not found.");
            }

            return Ok(inventory);
        }

        // Bulk stock management - Admin only
        [Authorize(Policy = "CanManageProducts")]
        [HttpPut("bulk-stock")]
        public async Task<IActionResult> BulkUpdateStock(
            [FromBody] List<BulkInventoryUpdateDto> items,
            CancellationToken cancellationToken)
        {
            if (items == null || items.Count == 0)
            {
                return BadRequest(
                    "At least one inventory item is required.");
            }

            var inventoryList =
                await _productService.BulkUpdateStockAsync(
                    items,
                    cancellationToken);

            return Ok(inventoryList);
        }

        // Download product image - public
        [HttpGet("{id}/image")]
        public async Task<IActionResult> DownloadImage(
            int id,
            CancellationToken cancellationToken)
        {
            var blobName = $"products/{id}/image";

            var sasUrl =
                await _blobStorageService.GetImageSasUrlAsync(
                    blobName,
                    cancellationToken);

            if (sasUrl == null)
            {
                return NotFound("Product image not found.");
            }

            return Ok(new
            {
                ProductId = id,
                ImageUrl = sasUrl,
                ExpiresInMinutes = 15
            });
        }
    }
}
