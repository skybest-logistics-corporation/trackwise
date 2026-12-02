using Trackwise.Application.Abstractions;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.TariffCommands.RemoveTariffRate;

public record RemoveTariffRateCommand(
    Guid RateId,
    Guid? TariffId = null,
    bool ForceUnlinkDependents = false) : ICommand<Result>;
