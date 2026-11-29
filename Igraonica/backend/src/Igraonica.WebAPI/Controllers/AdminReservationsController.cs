using Igraonica.Application.Abstractions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Services;
using Igraonica.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Igraonica.WebAPI.Controllers;

[ApiController]
[Route("api/admin/reservations")]
[Authorize(Roles = nameof(UserRole.Administrator))]
public class AdminReservationsController : ControllerBase
{
    private readonly IReservationService _service;
    private readonly ICurrentUserService _currentUser;

    public AdminReservationsController(IReservationService service, ICurrentUserService currentUser)
    {
        _service = service;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<ReservationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] AdminReservationFilterQuery query, CancellationToken ct) =>
        Ok(await _service.GetFilteredAsync(query, ct));

    [HttpPost("{id:guid}/confirm")]
    [ProducesResponseType(typeof(ReservationDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Confirm(Guid id, CancellationToken ct) =>
        Ok(await _service.ConfirmArrivalAsync(id, _currentUser.UserId, ct));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(Guid id, [FromQuery] string? reason, CancellationToken ct)
    {
        await _service.CancelByAdminAsync(id, _currentUser.UserId, reason, ct);
        return NoContent();
    }
}
