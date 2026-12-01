using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>One live reading of a virtual server; a figure the platform does not report is <see langword="null"/>. Sizes are in bytes.</summary>
/// <param name="State">Power and lifecycle state, or <see langword="null"/> when the platform reports none.</param>
/// <param name="CpuPercent">Processor use from 0 to 100.</param>
/// <param name="MemoryUsedBytes">Memory in use.</param>
/// <param name="MemoryLimitBytes">Memory the plan allows.</param>
/// <param name="DiskUsedBytes">Disk in use.</param>
/// <param name="DiskLimitBytes">Disk the plan allows.</param>
/// <param name="BandwidthUsedBytes">Traffic used in the current period.</param>
/// <param name="BandwidthLimitBytes">Traffic the plan allows in the period.</param>
/// <param name="ReadAt">When the platform was read.</param>
public sealed record VirtualServerUsageDto(
    VirtualServerState? State,
    double? CpuPercent,
    long? MemoryUsedBytes,
    long? MemoryLimitBytes,
    long? DiskUsedBytes,
    long? DiskLimitBytes,
    long? BandwidthUsedBytes,
    long? BandwidthLimitBytes,
    DateTimeOffset ReadAt);
