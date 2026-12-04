namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// Thrown by a queued handler whose lifecycle call of a service was not sent because another call of the same service was in flight
/// (<see cref="ServiceLifecycleGuard"/>). It is not a refusal: the bus retries the delivery, and the retry finds the service free.
/// </summary>
public sealed class ServiceLifecycleBusyException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="ServiceLifecycleBusyException"/> class.</summary>
    public ServiceLifecycleBusyException()
        : base("Another lifecycle call of the service is in flight.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ServiceLifecycleBusyException"/> class.</summary>
    /// <param name="message">The message.</param>
    public ServiceLifecycleBusyException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ServiceLifecycleBusyException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public ServiceLifecycleBusyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ServiceLifecycleBusyException"/> class for a service.</summary>
    /// <param name="serviceId">The service another call holds.</param>
    public ServiceLifecycleBusyException(int serviceId)
        : base($"Another lifecycle call of service {serviceId} is in flight.")
    {
    }
}
