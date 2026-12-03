using CommonService.Annotations;
using CommonService.Common;
using Microsoft.AspNetCore.Authorization;
using CommonService.Filters;
using Microsoft.AspNetCore.Mvc;
using ProductService.Models.Request;
using ProductService.Models.Response;
using ProductService.Services.Interface;
using ProductService.Utils.Enum;

namespace ProductService.Controllers;

[ApiController]
[Route("api/v1/products")]
public class ProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    // GET: /api/v1/products?searchTerm=áo&categoryId=...&status=0&pageNumber=1&pageSize=10
    [HttpGet]
    [AllowAnonymous]
    [ApiMessage("Products retrieved successfully.")]
    public async Task<ActionResult<ResultPaginationDto<ProductResponse>>> GetAllProducts(
        [FromQuery] ProductFilterRequest filter)
    {
        if (filter.IncludeDeleted)
        {
            if (User.Identity?.IsAuthenticated != true)
                return Unauthorized();

            if (!User.IsInRole("ADMIN"))
                return Forbid();
        }

        var result = await _productService.GetPagedProductsAsync(filter);
        return Ok(result);
    }

    // GET: /api/v1/products/{id}
    [HttpGet("{id}")]
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [ApiMessage("Product retrieved successfully.")]
    public async Task<ActionResult<ProductResponse>> GetProductById(Guid id)
    {
        var product = await _productService.GetProductByIdAsync(id);
        return Ok(product);
    }

    // POST: /api/v1/products
    [HttpPost]
    [RequiresPermission("POST", "/api/v1/products")]
    [ApiMessage("Product created successfully.")]
    public async Task<ActionResult<ProductResponse>> CreateProduct(
        [FromBody] CreateProductRequest request)
    {
        var product = await _productService.CreateProductAsync(request);
        return StatusCode(201, product);
    }

    // PUT: /api/v1/products/{id}
    [HttpPut("{id}")]
    [RequiresPermission("PUT", "/api/v1/products/{id}")]
    [ApiMessage("Product updated successfully.")]
    public async Task<ActionResult<ProductResponse>> UpdateProduct(
        Guid id, [FromBody] UpdateProductRequest request)
    {
        var product = await _productService.UpdateProductAsync(id, request);
        return Ok(product);
    }

    // DELETE: /api/v1/products/{id}  (Soft delete)
    [HttpDelete("{id}")]
    [RequiresPermission("DELETE", "/api/v1/products/{id}")]
    [ApiMessage("Product deleted successfully.")]
    public async Task<IActionResult> DeleteProduct(Guid id)
    {
        await _productService.DeleteProductAsync(id);
        return Ok(null);
    }

    // PATCH: /api/v1/products/{id}/status
    //Used to Lock (Stop selling) or unlock the product (Impl.md)
    [HttpPatch("{id}/status")]
    [RequiresPermission("PATCH", "/api/v1/products/{id}/status")]
    [ApiMessage("Product status updated successfully.")]
    public async Task<IActionResult> ToggleProductStatus(
        Guid id, [FromBody] ProductStatus newStatus)
    {
        await _productService.ToggleProductStatusAsync(id, newStatus);
        return Ok(null);
    }

    // PATCH: /api/v1/products/{id}/restore  — Restore product that has been soft deleted
    [HttpPatch("{id}/restore")]
    [RequiresPermission("PATCH", "/api/v1/products/{id}/restore")]
    [ApiMessage("Product restored successfully.")]
    public async Task<IActionResult> RestoreProduct(Guid id)
    {
        await _productService.RestoreProductAsync(id);
        return Ok(null);
    }
}
