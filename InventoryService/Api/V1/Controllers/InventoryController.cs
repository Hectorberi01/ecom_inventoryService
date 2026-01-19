using InventoryService.Application.DTOs;
using InventoryService.Application.Services;
using InventoryService.Domain.ValueObjects;
using Microsoft.AspNetCore.Mvc;

namespace InventoryService.API.V1.Controllers;

/// <summary>
/// Inventory management endpoints for stock operations
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/inventory")]
[ApiVersion("1.0")]
[Produces("application/json")]
public class InventoryController : ControllerBase
{
    private readonly IInventoryService _inventoryService;
    private readonly ILogger<InventoryController> _logger;

    public InventoryController(
        IInventoryService inventoryService,
        ILogger<InventoryController> logger)
    {
        _inventoryService = inventoryService;
        _logger = logger;
    }
    
    /// <summary>
    /// Create initial inventory item with stock
    /// </summary>
    /// <param name="request">Stock key and initial quantity</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Created inventory item details</returns>
    [HttpPost("items")]
    [ProducesResponseType(typeof(CreateInventoryItemResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateInventoryItemResponse>> CreateInventoryItem(
        [FromBody] CreateInventoryItemRequest request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Creating inventory item for {StockKey} with initial quantity {Quantity}",
            request.StockKey.ToHashKey(),
            request.InitialQuantity);

        try
        {
            var result = await _inventoryService.CreateInventoryItemAsync(
                request.StockKey,
                request.InitialQuantity,
                request.ReorderPoint,
                request.ReorderQuantity,
                cancellationToken);

            return CreatedAtAction(
                nameof(CheckAvailability),
                new { },
                new CreateInventoryItemResponse
                {
                    InventoryItemId = result.Id,
                    StockKey = request.StockKey,
                    AvailableQuantity = result.AvailableQuantity,
                    Message = "Inventory item created successfully"
                });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Inventory item already exists for {StockKey}", request.StockKey.ToHashKey());
            return Conflict(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid request for creating inventory item");
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Check stock availability for a given quantity
    /// </summary>
    /// <param name="request">Stock key and quantity to check</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Availability result with current quantities</returns>
    [HttpPost("availability")]
    [ProducesResponseType(typeof(AvailabilityCheckResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AvailabilityCheckResult>> CheckAvailability(
        [FromBody] CheckAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Checking availability for {StockKey}, Quantity: {Quantity}",
            request.StockKey.ToHashKey(),
            request.Quantity);

        var result = await _inventoryService.CheckAvailabilityAsync(
            request.StockKey,
            request.Quantity,
            cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Reserve stock for a cart/checkout (with TTL)
    /// </summary>
    /// <param name="request">Reservation details including stock key and quantity</param>
    /// <param name="idempotencyKey">Optional idempotency key for duplicate prevention</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Reservation result with ID and expiration time</returns>
    [HttpPost("reservations")]
    [ProducesResponseType(typeof(ReservationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReservationResult>> ReserveStock(
        [FromBody] ReserveStockRequest request,
        [FromHeader(Name = "X-Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        // Use header idempotency key if provided, otherwise use request value
        request.IdempotencyKey = idempotencyKey ?? request.IdempotencyKey;

        _logger.LogInformation(
            "Reserving stock for {StockKey}, Quantity: {Quantity}, IdempotencyKey: {Key}",
            request.StockKey.ToHashKey(),
            request.Quantity,
            request.IdempotencyKey);

        try
        {
            var result = await _inventoryService.ReserveStockAsync(request, cancellationToken);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Failed to reserve stock");
            return Conflict(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Release a reservation (cart abandoned, payment failed, etc.)
    /// </summary>
    /// <param name="id">Reservation ID</param>
    /// <param name="request">Optional release reason</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>No content on success</returns>
    [HttpPost("reservations/{id:guid}/release")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReleaseReservation(
        Guid id,
        [FromBody] ReleaseReservationRequest? request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Releasing reservation {ReservationId}, Reason: {Reason}",
            id,
            request?.Reason);

        await _inventoryService.ReleaseReservationAsync(
            id,
            request?.Reason,
            cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Commit a reservation to final sale (payment validated)
    /// </summary>
    /// <param name="id">Reservation ID</param>
    /// <param name="request">Optional order ID reference</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>No content on success</returns>
    [HttpPost("reservations/{id:guid}/commit")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CommitReservation(
        Guid id,
        [FromBody] CommitReservationRequest? request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Committing reservation {ReservationId}, OrderId: {OrderId}",
            id,
            request?.OrderId);

        try
        {
            await _inventoryService.CommitReservationAsync(
                id,
                request?.OrderId,
                cancellationToken);

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Failed to commit reservation {ReservationId}", id);
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Adjust stock manually (admin/seller only)
    /// </summary>
    /// <param name="request">Adjustment details including delta and reason</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>No content on success</returns>
    [HttpPost("adjustments")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    // [Authorize(Roles = "Seller,Admin")] // Uncomment when auth is implemented
    public async Task<IActionResult> AdjustStock(
        [FromBody] AdjustStockRequest request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Adjusting stock for {StockKey}, Delta: {Delta}, Reason: {Reason}",
            request.StockKey.ToHashKey(),
            request.Delta,
            request.Reason);

        try
        {
            // TODO: Get performedBy from claims
            await _inventoryService.AdjustStockAsync(
                request.StockKey,
                request.Delta,
                request.Reason,
                null,
                cancellationToken);

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Failed to adjust stock");
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Restock inventory (new shipment arrived)
    /// </summary>
    /// <param name="request">Restock details including quantity and reason</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>No content on success</returns>
    [HttpPost("restock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    // [Authorize(Roles = "Seller,Admin")] // Uncomment when auth is implemented
    public async Task<IActionResult> Restock(
        [FromBody] RestockRequest request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Restocking {StockKey}, Quantity: {Quantity}, Reason: {Reason}",
            request.StockKey.ToHashKey(),
            request.Quantity,
            request.Reason);

        try
        {
            await _inventoryService.RestockAsync(
                request.StockKey,
                request.Quantity,
                request.Reason,
                cancellationToken);

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Failed to restock");
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Get inventory item by stock key
    /// </summary>
    /// <param name="request">Stock key to lookup</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Inventory item details</returns>
    [HttpPost("items/by-stockkey")]
    [ProducesResponseType(typeof(InventoryItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InventoryItemDto>> GetInventoryByStockKey(
        [FromBody] StockKey request,
        CancellationToken cancellationToken)
    {
        var item = await _inventoryService.GetInventoryAsync(request, cancellationToken);

        if (item == null)
            return NotFound();

        return Ok(item);
    }

    /// <summary>
    /// Get all inventory items for a seller
    /// </summary>
    /// <param name="sellerId">Seller ID</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of inventory items</returns>
    [HttpGet("seller/{sellerId:guid}")]
    [ProducesResponseType(typeof(List<InventoryItemDto>), StatusCodes.Status200OK)]
    // [Authorize] // Uncomment when auth is implemented
    public async Task<ActionResult<List<InventoryItemDto>>> GetSellerInventory(
        Guid sellerId,
        CancellationToken cancellationToken)
    {
        // TODO: Verify user has access to this seller's inventory

        var items = await _inventoryService.GetSellerInventoryAsync(
            sellerId,
            cancellationToken);

        return Ok(items);
    }
}

/// <summary>
/// Request to release a reservation
/// </summary>
public class ReleaseReservationRequest
{
    /// <summary>
    /// Reason for releasing the reservation
    /// </summary>
    public string? Reason { get; set; }
}

/// <summary>
/// Request to commit a reservation
/// </summary>
public class CommitReservationRequest
{
    /// <summary>
    /// Order ID that this reservation is being committed for
    /// </summary>
    public string? OrderId { get; set; }
}