using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EnterpriseApp.API.Controllers;


// Full CRUD REST API for Products.
// Role-based authorization: GET = any authenticated user, mutations = Manager/Admin.
[Tags("Products")]
[Authorize]
[EnableRateLimiting("api")]
public class ProductsController : BaseApiController
{
    private readonly IProductService _productService;
    private readonly ILogger<ProductsController> _logger;

    public ProductsController(IProductService productService, ILogger<ProductsController> logger)
    {
        _productService = productService;
        _logger = logger;
    }

    // Get paginated products with optional search and category filter.
    [HttpGet]
    [ProducesResponseType(200)]
    public async Task<IActionResult> GetAll([FromQuery] ProductFilterDto filter, CancellationToken ct)
    {
        var result = await _productService.GetAllAsync(filter, ct);
        return Ok(result);
    }

    // Get a single product by ID.
    [HttpGet("{id:int}")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await _productService.GetByIdAsync(id, ct);
        return result.Success ? Ok(result) : NotFound(result);
    }

    // Create a new product. [Manager, Admin]
    [HttpPost]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(201)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> Create([FromBody] CreateProductDto dto, CancellationToken ct)
    {
        var result = await _productService.CreateAsync(dto, CurrentUserEmail, ct);
        if (!result.Success) return BadRequest(result);

        return CreatedAtAction(nameof(GetById), new { id = result.Data!.Id }, result);
    }

    // Update an existing product. [Manager, Admin]
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateProductDto dto, CancellationToken ct)
    {
        var result = await _productService.UpdateAsync(id, dto, CurrentUserEmail, ct);
        return result.Success ? Ok(result) : result.StatusCode == 404 ? NotFound(result) : BadRequest(result);
    }

    // Soft-delete a product. [Admin only]
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _productService.DeleteAsync(id, CurrentUserEmail, ct);
        return result.Success ? Ok(result) : NotFound(result);
    }

    // Get products with stock below threshold. Uses stored procedure.
    [HttpGet("low-stock")]
    [Authorize(Roles = "Admin,Manager")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> GetLowStock([FromQuery] int threshold = 10, CancellationToken ct = default)
    {
        var result = await _productService.GetLowStockAsync(threshold, ct);
        return Ok(result);
    }
}
