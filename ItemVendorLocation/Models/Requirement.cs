using System;
using System.Collections.Generic;

namespace ItemVendorLocation.Models;

public enum RequirementStatus
{
    Met,
    Unknown,
    NotMet,
}

public class Requirement(string description, Func<RequirementStatus> getStatus)
{
    public string Description { get; } = description;
    public RequirementStatus Status => getStatus();

    public static RequirementStatus Combine(IEnumerable<RequirementStatus> statuses)
    {
        var combined = RequirementStatus.Met;
        foreach (var status in statuses)
        {
            if (status == RequirementStatus.NotMet)
            {
                return RequirementStatus.NotMet;
            }

            if (status == RequirementStatus.Unknown)
            {
                combined = RequirementStatus.Unknown;
            }
        }

        return combined;
    }
}
