namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>A size a virtual server can be created on or moved to, as the platform lists it for the admin who builds a product.</summary>
/// <param name="Name">The plan name exactly as the platform knows it; a product stores it as its package.</param>
/// <param name="CpuCores">The number of virtual processors, or <see langword="null"/> when the platform does not say.</param>
/// <param name="MemoryBytes">The memory in bytes, or <see langword="null"/> when the platform does not say.</param>
/// <param name="DiskBytes">The disk size in bytes, or <see langword="null"/> when the platform does not say.</param>
public sealed record VirtualServerPlanDto(string Name, int? CpuCores, long? MemoryBytes, long? DiskBytes);
