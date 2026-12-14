using Previta.Domain.Common;

namespace Previta.Domain.Clinical.ExamTypes;

/// <summary>Família de um exame complementar, para agrupar e filtrar o catálogo.</summary>
public enum ExamTypeCategory
{
    /// <summary>Análises clínicas (hemograma, glicemia, toxicologia, ...).</summary>
    Laboratory,

    /// <summary>Imagiologia (raio-X do tórax, ecografia, ...).</summary>
    Imaging,

    /// <summary>Provas funcionais (audiometria, espirometria, ECG, acuidade visual, ...).</summary>
    Functional,

    /// <summary>Avaliações clínicas complementares (psicológica, oftalmológica, ...).</summary>
    Clinical,

    Other,
}

public enum ExamTypeStatus
{
    Active,
    Inactive,
}

/// <summary>
/// Exame complementar do catálogo da organização (audiometria, espirometria, ...). Cada exame de medicina do
/// trabalho pede um ou mais destes. Desactivar tira-o das escolhas novas sem mexer nos exames já feitos.
/// </summary>
public sealed class ExamType : AggregateRoot, ITenantOwned
{
    public const int NameMaxLength = 120;

    private ExamType(Guid id, Guid tenantId, string name, ExamTypeCategory category)
        : base(id)
    {
        TenantId = tenantId;
        Name = name;
        Category = category;
        Status = ExamTypeStatus.Active;
    }

    private ExamType()
    {
        Name = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; }

    public ExamTypeCategory Category { get; private set; }

    public ExamTypeStatus Status { get; private set; }

    public bool IsActive => Status == ExamTypeStatus.Active;

    /// <summary>Catálogo base proposto a uma organização nova, editável depois.</summary>
    public static readonly IReadOnlyList<(string Name, ExamTypeCategory Category)> Defaults =
    [
        ("Exame clínico geral", ExamTypeCategory.Clinical),
        ("Acuidade visual", ExamTypeCategory.Functional),
        ("Audiometria tonal", ExamTypeCategory.Functional),
        ("Espirometria", ExamTypeCategory.Functional),
        ("Electrocardiograma (ECG)", ExamTypeCategory.Functional),
        ("Raio-X do tórax", ExamTypeCategory.Imaging),
        ("Hemograma completo", ExamTypeCategory.Laboratory),
        ("Glicemia em jejum", ExamTypeCategory.Laboratory),
        ("Perfil lipídico", ExamTypeCategory.Laboratory),
        ("Função renal (ureia e creatinina)", ExamTypeCategory.Laboratory),
        ("Função hepática (TGO e TGP)", ExamTypeCategory.Laboratory),
        ("Urina tipo II", ExamTypeCategory.Laboratory),
        ("Teste rápido de malária", ExamTypeCategory.Laboratory),
        ("Pesquisa de álcool e drogas", ExamTypeCategory.Laboratory),
        ("Avaliação psicológica", ExamTypeCategory.Clinical),
    ];

    public static Result<ExamType> Create(Guid id, Guid tenantId, string? name, ExamTypeCategory category)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("O tenant é obrigatório.", nameof(tenantId));
        }

        var normalized = NormalizeName(name);
        if (normalized.IsFailure)
        {
            return normalized.Error;
        }

        return Enum.IsDefined(category) ? new ExamType(id, tenantId, normalized.Value, category) : ExamTypeErrors.CategoryInvalid;
    }

    public Result Update(string? name, ExamTypeCategory category)
    {
        var normalized = NormalizeName(name);
        if (normalized.IsFailure)
        {
            return Result.Failure(normalized.Error);
        }

        if (!Enum.IsDefined(category))
        {
            return Result.Failure(ExamTypeErrors.CategoryInvalid);
        }

        Name = normalized.Value;
        Category = category;
        return Result.Success();
    }

    public Result Deactivate()
    {
        if (!IsActive)
        {
            return Result.Failure(ExamTypeErrors.AlreadyInactive);
        }

        Status = ExamTypeStatus.Inactive;
        return Result.Success();
    }

    public Result Activate()
    {
        if (IsActive)
        {
            return Result.Failure(ExamTypeErrors.AlreadyActive);
        }

        Status = ExamTypeStatus.Active;
        return Result.Success();
    }

    private static Result<string> NormalizeName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length is 0 or > NameMaxLength ? ExamTypeErrors.NameInvalid : trimmed;
    }
}

public static class ExamTypeErrors
{
    public static readonly Error NameInvalid =
        Error.Validation("CLINICAL.EXAM_TYPE.NAME_INVALID", "O nome é obrigatório e tem no máximo 120 caracteres.");

    public static readonly Error CategoryInvalid =
        Error.Validation("CLINICAL.EXAM_TYPE.CATEGORY_INVALID", "Categoria inválida.");

    public static readonly Error NameTaken =
        Error.Conflict("CLINICAL.EXAM_TYPE.NAME_TAKEN", "Já existe um exame com este nome no catálogo.");

    public static readonly Error AlreadyActive =
        Error.Conflict("CLINICAL.EXAM_TYPE.ALREADY_ACTIVE", "O exame já está activo no catálogo.");

    public static readonly Error AlreadyInactive =
        Error.Conflict("CLINICAL.EXAM_TYPE.ALREADY_INACTIVE", "O exame já está inactivo no catálogo.");

    public static readonly Error Inactive =
        Error.Unprocessable("CLINICAL.EXAM_TYPE.INACTIVE", "Este exame está inactivo no catálogo e não pode ser pedido.");

    public static readonly Error NotFound =
        Error.NotFound("CLINICAL.EXAM_TYPE.NOT_FOUND", "O exame não existe no catálogo.");
}
