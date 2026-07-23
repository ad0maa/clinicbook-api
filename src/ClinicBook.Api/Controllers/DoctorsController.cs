using ClinicBook.Application.Appointments;
using ClinicBook.Application.Doctors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api.Controllers;

[ApiController]
[Route("api/doctors")]
public class DoctorsController(DoctorService service, AppointmentService appointmentService) : ControllerBase
{
    [HttpGet]
    public Task<List<DoctorResponse>> GetAll(CancellationToken ct) => service.GetAllAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<DoctorResponse> GetById(Guid id, CancellationToken ct) => service.GetByIdAsync(id, ct);

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<DoctorResponse>> Create(CreateDoctorRequest request, CancellationToken ct)
    {
        var doctor = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = doctor.Id }, doctor);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public Task<DoctorResponse> Update(Guid id, CreateDoctorRequest request, CancellationToken ct) =>
        service.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/appointments")]
    [Authorize(Roles = "Admin")]
    public Task<List<AppointmentResponse>> GetAppointments(Guid id, CancellationToken ct) =>
        appointmentService.GetByDoctorAsync(id, ct);
}
