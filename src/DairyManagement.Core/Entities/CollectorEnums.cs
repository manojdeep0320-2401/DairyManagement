using System.Text.Json.Serialization;

namespace DairyManagement.Core.Entities;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EmploymentType
{
    Regular = 1,
    PartTime = 2,
    Contract = 3,
    Seasonal = 4
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ShiftType
{
    Morning = 1,
    Evening = 2
}
