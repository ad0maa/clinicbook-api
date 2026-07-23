using ClinicBook.Application.Appointments;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api.Controllers;

[ApiController]
[Route("api/appointments")]
public class AppointmentsController(AppointmentService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AppointmentResponse>> Book(BookAppointmentRequest request, CancellationToken ct)
    {
        var appointment = await service.BookAsync(request, ct);
        return Created($"/api/appointments/{appointment.Id}", appointment);
    }

    [HttpPost("{id:guid}/cancel")]
    public Task<AppointmentResponse> Cancel(Guid id, CancellationToken ct) => service.CancelAsync(id, ct);
}
