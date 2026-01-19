using Confluent.Kafka;
using InventoryService.Infrastructure.Kafka;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace InventoryService.API.V1.Controllers;

/// <summary>
/// Controller for testing Kafka event consumption
/// THIS IS FOR TESTING ONLY - Remove in production
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/test")]
[ApiVersion("1.0")]
[ApiExplorerSettings(IgnoreApi = false)] // Show in Swagger for testing
public class KafkaTestController : ControllerBase
{
    private readonly KafkaSettings _kafkaSettings;
    private readonly ILogger<KafkaTestController> _logger;

    public KafkaTestController(
        KafkaSettings kafkaSettings,
        ILogger<KafkaTestController> logger)
    {
        _kafkaSettings = kafkaSettings;
        _logger = logger;
    }

    /// <summary>
    /// Emit a test cart.checked_out event
    /// </summary>
    [HttpPost("events/cart-checkout")]
    [ProducesResponseType(typeof(EventPublishResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<EventPublishResult>> EmitCartCheckout(
        [FromBody] TestCartCheckoutRequest request)
    {
        var kafkaEvent = new
        {
            eventId = Guid.NewGuid().ToString(),
            eventType = "cart.checked_out",
            aggregateId = request.CartId,
            aggregateType = "Cart",
            version = 1,
            timestamp = DateTimeOffset.UtcNow,
            payload = new
            {
                cartId = request.CartId,
                userId = request.UserId,
                items = request.Items.Select(i => new
                {
                    sellerId = i.SellerId,
                    productId = i.ProductId,
                    variantId = i.VariantId,
                    quantity = i.Quantity,
                    options = i.Options?.Select(o => new
                    {
                        optionId = o.OptionId,
                        optionCode = o.OptionCode,
                        optionValueId = o.OptionValueId,
                        optionValue = o.OptionValue
                    })
                })
            },
            metadata = new
            {
                source = "test-controller",
                environment = "testing"
            }
        };

        var result = await PublishEventAsync("cart.events", kafkaEvent);
        return Ok(result);
    }

    /// <summary>
    /// Emit a test payment.succeeded event
    /// </summary>
    [HttpPost("events/payment-succeeded")]
    [ProducesResponseType(typeof(EventPublishResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<EventPublishResult>> EmitPaymentSucceeded(
        [FromBody] TestPaymentRequest request)
    {
        var kafkaEvent = new
        {
            eventId = Guid.NewGuid().ToString(),
            eventType = "payment.succeeded",
            aggregateId = request.PaymentId,
            aggregateType = "Payment",
            version = 1,
            timestamp = DateTimeOffset.UtcNow,
            payload = new
            {
                paymentId = request.PaymentId,
                orderId = request.OrderId,
                reservationIds = request.ReservationIds
            },
            metadata = new
            {
                source = "test-controller",
                environment = "testing"
            }
        };

        var result = await PublishEventAsync("payment.events", kafkaEvent);
        return Ok(result);
    }

    /// <summary>
    /// Emit a test payment.failed event
    /// </summary>
    [HttpPost("events/payment-failed")]
    [ProducesResponseType(typeof(EventPublishResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<EventPublishResult>> EmitPaymentFailed(
        [FromBody] TestPaymentRequest request)
    {
        var kafkaEvent = new
        {
            eventId = Guid.NewGuid().ToString(),
            eventType = "payment.failed",
            aggregateId = request.PaymentId,
            aggregateType = "Payment",
            version = 1,
            timestamp = DateTimeOffset.UtcNow,
            payload = new
            {
                paymentId = request.PaymentId,
                orderId = request.OrderId,
                reservationIds = request.ReservationIds,
                reason = "Insufficient funds"
            },
            metadata = new
            {
                source = "test-controller",
                environment = "testing"
            }
        };

        var result = await PublishEventAsync("payment.events", kafkaEvent);
        return Ok(result);
    }

    /// <summary>
    /// Emit a test order.cancelled event
    /// </summary>
    [HttpPost("events/order-cancelled")]
    [ProducesResponseType(typeof(EventPublishResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<EventPublishResult>> EmitOrderCancelled(
        [FromBody] TestOrderRequest request)
    {
        var kafkaEvent = new
        {
            eventId = Guid.NewGuid().ToString(),
            eventType = "order.cancelled",
            aggregateId = request.OrderId,
            aggregateType = "Order",
            version = 1,
            timestamp = DateTimeOffset.UtcNow,
            correlationId = request.CorrelationId ?? Guid.NewGuid().ToString(),
            payload = new
            {
                orderId = request.OrderId,
                reservationIds = request.ReservationIds,
                reason = request.Reason ?? "Customer request"
            },
            metadata = new
            {
                source = "test-controller",
                environment = "testing"
            }
        };

        var result = await PublishEventAsync("order.events", kafkaEvent);
        return Ok(result);
    }

    /// <summary>
    /// Emit a test return.received event
    /// </summary>
    [HttpPost("events/return-received")]
    [ProducesResponseType(typeof(EventPublishResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<EventPublishResult>> EmitReturnReceived(
        [FromBody] TestReturnRequest request)
    {
        var kafkaEvent = new
        {
            eventId = Guid.NewGuid().ToString(),
            eventType = "return.received",
            aggregateId = request.ReturnId,
            aggregateType = "Return",
            version = 1,
            timestamp = DateTimeOffset.UtcNow,
            payload = new
            {
                returnId = request.ReturnId,
                orderId = request.OrderId,
                items = request.Items.Select(i => new
                {
                    sellerId = i.SellerId,
                    productId = i.ProductId,
                    variantId = i.VariantId,
                    quantity = i.Quantity,
                    options = i.Options?.Select(o => new
                    {
                        optionId = o.OptionId,
                        optionCode = o.OptionCode,
                        optionValueId = o.OptionValueId,
                        optionValue = o.OptionValue
                    })
                })
            },
            metadata = new
            {
                source = "test-controller",
                environment = "testing"
            }
        };

        var result = await PublishEventAsync("return.events", kafkaEvent);
        return Ok(result);
    }

    /// <summary>
    /// Create test inventory item for testing
    /// </summary>
    [HttpPost("inventory/create-test-item")]
    [ProducesResponseType(typeof(TestInventoryItemResponse), StatusCodes.Status200OK)]
    public ActionResult<TestInventoryItemResponse> CreateTestInventoryItem()
    {
        var sellerId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var variantId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        var optionValueId = Guid.NewGuid();

        return Ok(new TestInventoryItemResponse
        {
            SellerId = sellerId,
            ProductId = productId,
            VariantId = variantId,
            OptionId = optionId,
            OptionValueId = optionValueId,
            SampleStockKey = new
            {
                sellerId = sellerId,
                productId = productId,
                variantId = variantId,
                options = new[]
                {
                    new
                    {
                        optionId = optionId,
                        optionCode = "size",
                        optionValueId = optionValueId
                    }
                }
            }
        });
    }

    private async Task<EventPublishResult> PublishEventAsync(string topic, object kafkaEvent)
    {
        var config = new ProducerConfig
        {
            BootstrapServers = _kafkaSettings.BootstrapServers
        };

        using var producer = new ProducerBuilder<string, string>(config).Build();

        var eventJson = JsonSerializer.Serialize(kafkaEvent, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        });

        _logger.LogInformation(
            "Publishing test event to topic {Topic}: {EventType}",
            topic,
            kafkaEvent.GetType().GetProperty("eventType")?.GetValue(kafkaEvent));

        try
        {
            var result = await producer.ProduceAsync(
                topic,
                new Message<string, string>
                {
                    Key = Guid.NewGuid().ToString(),
                    Value = eventJson
                });

            _logger.LogInformation(
                "Event published successfully to partition {Partition} offset {Offset}",
                result.Partition.Value,
                result.Offset.Value);

            return new EventPublishResult
            {
                Success = true,
                Topic = topic,
                Partition = result.Partition.Value,
                Offset = result.Offset.Value,
                EventJson = eventJson,
                Message = "Event published successfully. Check logs to see if consumer processes it."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to publish event to topic {Topic}", topic);

            return new EventPublishResult
            {
                Success = false,
                Topic = topic,
                Error = ex.Message
            };
        }
    }
}

// ============================================================================
// Request Models
// ============================================================================

public class TestCartCheckoutRequest
{
    public string CartId { get; set; } = $"test-cart-{Guid.NewGuid()}";
    public Guid? UserId { get; set; }
    public List<TestCartItem> Items { get; set; } = new();
}

public class TestCartItem
{
    public Guid SellerId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? VariantId { get; set; }
    public int Quantity { get; set; } = 1;
    public List<TestOption>? Options { get; set; }
}

public class TestOption
{
    public Guid OptionId { get; set; }
    public string? OptionCode { get; set; }
    public Guid? OptionValueId { get; set; }
    public string? OptionValue { get; set; }
}

public class TestPaymentRequest
{
    public string PaymentId { get; set; } = $"test-payment-{Guid.NewGuid()}";
    public string? OrderId { get; set; }
    public List<Guid> ReservationIds { get; set; } = new();
    public string? CorrelationId { get; set; }
}

public class TestOrderRequest
{
    public string OrderId { get; set; } = $"test-order-{Guid.NewGuid()}";
    public List<Guid> ReservationIds { get; set; } = new();
    public string? Reason { get; set; }
    public string? CorrelationId { get; set; }
}

public class TestReturnRequest
{
    public string ReturnId { get; set; } = $"test-return-{Guid.NewGuid()}";
    public string? OrderId { get; set; }
    public List<TestCartItem> Items { get; set; } = new();
    public string? CorrelationId { get; set; }
}

// ============================================================================
// Response Models
// ============================================================================

public class EventPublishResult
{
    public bool Success { get; set; }
    public string Topic { get; set; } = string.Empty;
    public int? Partition { get; set; }
    public long? Offset { get; set; }
    public string? EventJson { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }
}

public class TestInventoryItemResponse
{
    public Guid SellerId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? VariantId { get; set; }
    public Guid OptionId { get; set; }
    public Guid OptionValueId { get; set; }
    public object? SampleStockKey { get; set; }
}