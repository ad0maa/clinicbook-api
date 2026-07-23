using ClinicBook.Application.Appointments;
using ClinicBook.Application.Patients;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api.Controllers;

[ApiController]
[Route("api/patients")]
public class PatientsController(PatientService service, AppointmentService appointmentService) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public Task<List<PatientResponse>> GetAll(CancellationToken ct) => service.GetAllAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<PatientResponse> GetById(Guid id, CancellationToken ct) => service.GetByIdAsync(id, ct);

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PatientResponse>> Create(CreatePatientRequest request, CancellationToken ct)
    {
        var patient = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = patient.Id }, patient);
    }

    [HttpPut("{id:guid}")]
    public Task<PatientResponse> Update(Guid id, CreatePatientRequest request, CancellationToken ct) =>
        service.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/appointments")]
    public Task<List<AppointmentResponse>> GetAppointments(Guid id, CancellationToken ct) =>
        appointmentService.GetByPatientAsync(id, ct);
}
