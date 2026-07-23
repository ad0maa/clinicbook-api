using ClinicBook.Application.Abstractions;

namespace ClinicBook.Infrastructure;

public class SystemClock : IClock
{
    public DateTime Now => DateTime.Now; // clinic-local by design (see spec)
}
