using Contracts;
using Microsoft.AspNetCore.Mvc;
using PaymentsService.Application;
using PaymentsService.Domain;
using Swashbuckle.AspNetCore.Annotations;

namespace PaymentsService.Controllers;

[ApiController]
[Produces("application/json")]
[Route("accounts")]
public sealed class AccountsController(AccountService service) : ControllerBase
{
    [HttpPost]
    [Consumes("application/x-www-form-urlencoded")]
    [SwaggerOperation(Summary = "Создать счёт", Description = "Создаёт единственный счёт пользователя с нулевым балансом.")]
    [ProducesResponseType(typeof(Account), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> Create([FromForm] Guid userId, CancellationToken ct)
    {
        if (userId == Guid.Empty)
            return BadRequest(new { error = "Укажите идентификатор пользователя." });
        var account = await service.CreateAsync(userId, ct);
        return account is null
            ? Conflict(new { error = "У пользователя уже есть счёт." })
            : Created($"/accounts/{userId}/balance", account);
    }

    [HttpPost("{userId:guid}/deposit")]
    [Consumes("application/x-www-form-urlencoded")]
    [SwaggerOperation(Summary = "Пополнить счёт", Description = "Атомарно увеличивает баланс на положительную сумму.")]
    [ProducesResponseType(typeof(Account), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Deposit(Guid userId, [FromForm] decimal amount, CancellationToken ct)
    {
        if (userId == Guid.Empty || !Money.IsValid(amount))
            return BadRequest(new { error = "Укажите пользователя и положительную сумму с точностью до копеек." });
        var account = await service.DepositAsync(userId, amount, ct);
        return account is null ? NotFound(new { error = "Счёт не найден." }) : Ok(account);
    }

    [HttpGet("{userId:guid}/balance")]
    [SwaggerOperation(Summary = "Посмотреть баланс счёта", Description = "Возвращает текущий баланс указанного пользователя.")]
    [ProducesResponseType(typeof(Account), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Balance(Guid userId, CancellationToken ct)
    {
        if (userId == Guid.Empty)
            return BadRequest(new { error = "Укажите идентификатор пользователя." });
        var account = await service.GetAsync(userId, ct);
        return account is null ? NotFound(new { error = "Счёт не найден." }) : Ok(account);
    }
}
