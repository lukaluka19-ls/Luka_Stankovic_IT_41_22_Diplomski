using Igraonica.Application.Abstractions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Services;
using Igraonica.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Igraonica.WebAPI.Controllers;

[ApiController]
[Route("api/reservations")]
[Authorize]
public class ReservationsController : ControllerBase
{
    private readonly IReservationService _service;
    private readonly ICurrentUserService _currentUser;

    public ReservationsController(IReservationService service, ICurrentUserService currentUser)
    {
        _service = service;
        _currentUser = currentUser;
    }

    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Client))]
    [ProducesResponseType(typeof(ReservationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateReservationRequest request, CancellationToken ct)
    {
        var result = await _service.CreateAsync(request, _currentUser.UserId, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [HttpGet("my")]
    [Authorize(Roles = nameof(UserRole.Client))]
    [ProducesResponseType(typeof(PagedResultDto<ReservationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMy([FromQuery] int page = 1, [FromQuery] int pageSize = Paging.DefaultPageSize,
        CancellationToken ct = default) =>
        Ok(await _service.GetByUserAsync(_currentUser.UserId, page, pageSize, ct));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ReservationDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var isAdmin = _currentUser.Role == UserRole.Administrator;
        return Ok(await _service.GetByIdAsync(id, _currentUser.UserId, isAdmin, ct));
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = nameof(UserRole.Client))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelReservationRequest request, CancellationToken ct)
    {
        await _service.CancelByClientAsync(id, _currentUser.UserId, request.Reason, ct);
        return NoContent();
    }
}
