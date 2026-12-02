using System;
using System.Collections.Generic;
using System.Text;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;

namespace Trackwise.Shared.Models.Carrier;

public class CarrierDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public CarrierType Type { get; set; }
    public string? ScacCode { get; set; }
    public string? IataCode { get; set; }
    public string? AccountNumber { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public bool IsActive { get; set; }
    public int ActiveTariffCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
