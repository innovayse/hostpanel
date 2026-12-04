namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>A size a virtual server can be created on or moved to, as the platform lists it for the admin who builds a product.</summary>
/// <param name="Name">The plan name exactly as the platform knows it; a product stores it as its package.</param>
/// <param name="CpuCores">The number of virtual processors, or <see langword="null"/> when the platform does not say.</param>
/// <param name="MemoryBytes">The memory in bytes, or <see langword="null"/> when the platform does not say.</param>
/// <param name="DiskBytes">The disk size in bytes, or <see langword="null"/> when the platform does not say.</param>
/// <param name="DisplayName">The name to show people, or <see langword="null"/> to show <paramref name="Name"/>; it is never stored or sent back to the platform.</param>
public sealed record VirtualServerPlanDto(string Name, int? CpuCores, long? MemoryBytes, long? DiskBytes, string? DisplayName = null);
