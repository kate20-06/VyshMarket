using Contracts;
using Microsoft.AspNetCore.Mvc;
using OrdersService.Application;
using OrdersService.Domain;
using Swashbuckle.AspNetCore.Annotations;

namespace OrdersService.Controllers;

[ApiController]
[Produces("application/json")]
[Route("orders")]
public sealed class OrdersController(OrderService service) : ControllerBase
{
    [HttpPost]
    [Consumes("application/x-www-form-urlencoded")]
    [SwaggerOperation(Summary = "Создать заказ", Description = "Сохраняет заказ в статусе NEW и асинхронно запускает оплату.")]
    [ProducesResponseType(typeof(Order), 201)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> Create([FromForm] Guid userId, [FromForm] decimal amount, [FromForm] string description, CancellationToken ct)
    {
        if (userId == Guid.Empty || !Money.IsValid(amount) ||
            string.IsNullOrWhiteSpace(description) || description.Trim().Length > 1000)
            return BadRequest(new { error = "Укажите пользователя, положительную сумму с точностью до копеек и описание до 1000 символов." });

        var order = await service.CreateAsync(new CreateOrderRequest(userId, amount, description), ct);
        return Created($"/orders/{order.Id}?userId={order.UserId}", order);
    }

    [HttpGet]
    [SwaggerOperation(Summary = "Получить список заказов", Description = "Возвращает все заказы указанного пользователя.")]
    [ProducesResponseType(typeof(IReadOnlyList<Order>), 200)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> List([FromQuery] Guid userId, CancellationToken ct)
    {
        if (userId == Guid.Empty)
            return BadRequest(new { error = "Укажите идентификатор пользователя." });
        return Ok(await service.ListAsync(userId, ct));
    }

    [HttpGet("{orderId:guid}")]
    [SwaggerOperation(Summary = "Получить заказ и его статус", Description = "Возвращает заказ пользователя в статусе NEW, FINISHED или CANCELLED.")]
    [ProducesResponseType(typeof(Order), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> Get(Guid orderId, [FromQuery] Guid userId, CancellationToken ct)
    {
        if (userId == Guid.Empty || orderId == Guid.Empty)
            return BadRequest(new { error = "Укажите идентификаторы пользователя и заказа." });
        var order = await service.GetAsync(userId, orderId, ct);
        return order is null ? NotFound(new { error = "Заказ не найден." }) : Ok(order);
    }
}
