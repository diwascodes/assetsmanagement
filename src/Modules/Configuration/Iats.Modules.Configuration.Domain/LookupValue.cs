using System;
using System.Collections.Generic;
using System.Text;

namespace Iats.Modules.Configuration.Domain;

public sealed class LookupValue
{
    public int Id { get; set; }
    public string LookupType { get; set; } = string.Empty; // AssetStatus | AssetCondition | AcquisitionType
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}