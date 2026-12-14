using Previta.Domain.Clinical.ExamTypes;

namespace Previta.Application.Clinical.ExamTypes;

public sealed record ExamTypeDto(Guid Id, string Name, string Category, string Status, DateTimeOffset CreatedAt, long Version)
{
    public static ExamTypeDto From(ExamType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return new(type.Id, type.Name, type.Category.ToString(), type.Status.ToString(), type.CreatedAt, type.Version);
    }
}
