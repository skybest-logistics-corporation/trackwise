using System;
using System.Collections.Generic;
using System.Text;

namespace Trackwise.Domain.Primitives.Enums.FreightForwarding;

public enum ServiceScope
{
    PortToPort = 1,
    DoorToPort = 2,
    PortToDoor = 3,
    DoorToDoor = 4
}

public static class ServiceScopeExtensions
{
    public static bool HasOriginLeg(this ServiceScope s) =>
        s is ServiceScope.DoorToPort or ServiceScope.DoorToDoor;

    public static bool HasDestinationLeg(this ServiceScope s) =>
        s is ServiceScope.PortToDoor or ServiceScope.DoorToDoor;
}
