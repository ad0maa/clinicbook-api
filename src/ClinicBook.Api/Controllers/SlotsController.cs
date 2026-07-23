using ClinicBook.Application.Appointments;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api.Controllers;

[ApiController]
[Route("api/doctors/{doctorId:guid}/slots")]
public class SlotsController(SlotService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TimeSlot>> Get(Guid doctorId, [FromQuery] DateOnly date, CancellationToken ct) =>
        service.GetAvailableSlotsAsync(doctorId, date, ct);
}
