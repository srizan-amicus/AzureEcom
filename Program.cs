
using Asp.Versioning;
using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using EcommerceAPI.Mapping;
using EcommerceAPI.Middleware;
using EcommerceAPI.Repositories.Implementations;
using EcommerceAPI.Repositories.Interfaces;
using EcommerceAPI.Services.Implementations;
using EcommerceAPI.Services.Interfaces;
using EcommerceAPI.Validators;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Azure.Messaging.ServiceBus;

var builder = WebApplication.CreateBuilder(args);

// Controllers
builder.Services.AddControllers();

// Caching
builder.Services.AddMemoryCache();
builder.Services.AddResponseCaching();

// Azure Blob Storage
var blobServiceUri =
    builder.Configuration["AzureStorage:BlobServiceUri"]
    ?? throw new InvalidOperationException(
        "Azure Blob Storage URI is missing.");

// Azure authentication
TokenCredential credential;

if (builder.Environment.IsDevelopment())
{
    // Use Azure CLI login during local development.
    credential = new DefaultAzureCredential(
        new DefaultAzureCredentialOptions
        {
            ExcludeManagedIdentityCredential = true
        });
}
else
{
    // Allow Managed Identity in Azure deployments.
    credential = new DefaultAzureCredential();
}
// Register Blob Storage client
builder.Services.AddSingleton(
    new BlobServiceClient(
        new Uri(blobServiceUri),
        credential));

// Register Blob Storage service
builder.Services.AddScoped<IBlobStorageService, BlobStorageService>();

// Azure Service Bus configuration
var serviceBusNamespace =
    builder.Configuration["AzureServiceBus:FullyQualifiedNamespace"]
    ?? throw new InvalidOperationException(
        "Azure Service Bus namespace is missing.");

// Register Service Bus client
builder.Services.AddSingleton(
    new ServiceBusClient(serviceBusNamespace, credential));

builder.Services.AddScoped<
    IBlobStorageService,
    BlobStorageService>();

builder.Services.AddScoped<IBlobStorageService, BlobStorageService>();

// Rate limiter
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter =
        PartitionedRateLimiter.Create<HttpContext, string>(
            httpContext =>
            {
                var userId =
                    httpContext.User.FindFirstValue("oid")
                    ?? httpContext.User.FindFirstValue(
                        ClaimTypes.NameIdentifier);

                var partitionKey =
                    !string.IsNullOrEmpty(userId)
                        ? $"user:{userId}"
                        : $"anonymous:{httpContext.Connection.RemoteIpAddress}";

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    });
            });

    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;
});

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy
            .WithOrigins("http://localhost:3000")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// Repositories
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<IBrandRepository, BrandRepository>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IProductPriceRepository, ProductPriceRepository>();
builder.Services.AddScoped<IProductAvailabilityRepository, ProductAvailabilityRepository>();
builder.Services.AddScoped<ICartRepository, CartRepository>();
builder.Services.AddScoped<IAuthRepository, AuthRepository>();
builder.Services.AddScoped<IErrorLogRepository, ErrorLogRepository>();
builder.Services.AddScoped<IRequestAuditRepository, RequestAuditRepository>();
builder.Services.AddScoped<ICheckoutRepository, CheckoutRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<IAddressRepository, AddressRepository>();

// Services
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IBrandService, BrandService>();
builder.Services.AddScoped<IProductPriceService, ProductPriceService>();
builder.Services.AddScoped<IProductAvailabilityService, ProductAvailabilityService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddSingleton<IEventPublisher, EventPublisher>();

// FluentValidation
builder.Services.AddValidatorsFromAssemblyContaining<ProductDtoValidator>();
builder.Services.AddFluentValidationAutoValidation();

// AutoMapper
builder.Services.AddAutoMapper(cfg => { }, typeof(MappingProfile));

// Swagger
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc(
        "v1",
        new Microsoft.OpenApi.Models.OpenApiInfo
        {
            Title = "EcommerceAPI",
            Version = "v1"
        });

    options.DocInclusionPredicate(
        (documentName, apiDescription) =>
            apiDescription.GroupName == documentName);
});

// Microsoft Entra ID authentication
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(
        builder.Configuration.GetSection("AzureAd"));

// Authorization policies using Entra ID App Roles
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        "CanManageProducts",
        policy =>
            policy.RequireClaim(
                "roles",
                "CanManageProducts"));

    options.AddPolicy(
        "CanManageOrders",
        policy =>
            policy.RequireClaim(
                "roles",
                "CanManageOrders"));
});

// API versioning
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);

    options.AssumeDefaultVersionWhenUnspecified = true;

    options.ReportApiVersions = true;
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});

var app = builder.Build();

// HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseResponseCaching();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

app.UseCors("FrontendPolicy");

app.UseAuthentication();

app.UseRateLimiter();

app.UseAuthorization();

app.UseStaticFiles();

app.MapControllers();

app.Run();
