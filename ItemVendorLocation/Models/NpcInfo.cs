using System;
using System.Collections.Generic;
using System.Linq;

namespace ItemVendorLocation.Models
{
    public class NpcInfo
    {
        public uint Id;
        public string? Name;
        public string? ShopName;
        public List<Tuple<uint, string>>? Costs;
        public NpcLocation? Location;
        public List<Requirement>? Requirements;

        public RequirementStatus RequirementStatus => Requirements == null ? RequirementStatus.Met : Requirement.Combine(Requirements.Select(requirement => requirement.Status));
    }
}
