using Trackwise.Domain.Core;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;

namespace Trackwise.Domain.Entities;

/// <summary>
/// Represents a shipping line, airline, trucking company, or co-loader.
/// </summary>
public class Carrier : AuditableEntity, ITenantEntity
{
    public string Code { get; private set; } = default!;      // e.g., SCAC ("MAEU"), IATA ("5X"), or internal code
    public string Name { get; private set; } = default!;      // e.g., "Maersk Line", "DHL Global"
    public CarrierType Type { get; private set; }             // OceanLine, Airline, Trucker, Rail, CoLoader
    public string? ScacCode { get; private set; }             // Standard Carrier Alpha Code (Ocean/Truck)
    public string? IataCode { get; private set; }             // 2-char/3-digit IATA code (Air)
    public string? AccountNumber { get; private set; }        // Forwarder's contract account with carrier
    public string? ContactEmail { get; private set; }
    public string? ContactPhone { get; private set; }
    public bool IsActive { get; private set; }

    private readonly List<Tariff> _tariffs = [];
    public virtual IReadOnlyCollection<Tariff> Tariffs => _tariffs.AsReadOnly();

    protected Carrier() { }

    public static Carrier Create(
        string code,
        string name,
        CarrierType type,
        string? scacCode = null,
        string? iataCode = null,
        string? accountNumber = null,
        string? contactEmail = null,
        string? contactPhone = null)
    {
        var carrier = new Carrier
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Type = type,
            ScacCode = scacCode?.Trim().ToUpperInvariant(),
            IataCode = iataCode?.Trim().ToUpperInvariant(),
            AccountNumber = accountNumber?.Trim(),
            ContactEmail = contactEmail?.Trim(),
            ContactPhone = contactPhone?.Trim(),
            IsActive = true
        };

        carrier.DomainEvents.Add(new CarrierCreated(carrier.Id, carrier.Code, carrier.Name, carrier.Type));
        return carrier;
    }

    public void UpdateDetails(
        string? name,
        CarrierType? type,
        string? scacCode,
        string? iataCode,
        string? accountNumber,
        string? contactEmail,
        string? contactPhone)
    {
        if (!string.IsNullOrWhiteSpace(name)) Name = name.Trim();
        if (type.HasValue) Type = type.Value;
        ScacCode = scacCode?.Trim().ToUpperInvariant();
        IataCode = iataCode?.Trim().ToUpperInvariant();
        AccountNumber = accountNumber?.Trim();
        ContactEmail = contactEmail?.Trim();
        ContactPhone = contactPhone?.Trim();

        DomainEvents.Add(new CarrierUpdated(Id, Code, Name));
    }

    public void Deactivate()
    {
        IsActive = false;
        DomainEvents.Add(new CarrierDeactivated(Id, Code));
    }
}

public record CarrierCreated(Guid Id, string Code, string Name, CarrierType Type) : IDomainEvent;
public record CarrierUpdated(Guid Id, string Code, string Name) : IDomainEvent;
public record CarrierDeactivated(Guid Id, string Code) : IDomainEvent;
