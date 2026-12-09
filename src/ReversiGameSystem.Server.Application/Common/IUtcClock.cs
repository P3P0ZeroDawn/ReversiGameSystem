using System;

namespace ReversiGameSystem.Server.Application.Common;

public interface IUtcClock
{
    public DateTime UtcNow { get; }
}
