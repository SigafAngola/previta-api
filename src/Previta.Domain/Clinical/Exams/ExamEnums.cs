namespace Previta.Domain.Clinical.Exams;

/// <summary>Motivo do exame de medicina do trabalho.</summary>
public enum ExamKind
{
    /// <summary>Antes de começar a trabalhar.</summary>
    Admission,

    /// <summary>Vigilância periódica, conforme o risco da função.</summary>
    Periodic,

    /// <summary>Regresso após ausência por doença ou acidente.</summary>
    ReturnToWork,

    /// <summary>Mudança de função ou de exposição a riscos.</summary>
    JobChange,

    /// <summary>Saída da empresa.</summary>
    Dismissal,

    /// <summary>Pedido pontual (queixa, exposição acidental, ...).</summary>
    Occasional,
}

public enum ExamStatus
{
    /// <summary>Pedido, ainda sem data.</summary>
    Requested,

    /// <summary>Com data marcada.</summary>
    Scheduled,

    /// <summary>Concluído pelo médico, com aptidão emitida.</summary>
    Completed,

    Cancelled,
}

/// <summary>Conclusão do médico do trabalho, a única parte do exame que a entidade empregadora vê.</summary>
public enum Aptitude
{
    Fit,
    FitWithRestrictions,
    TemporarilyUnfit,
    Unfit,
}

/// <summary>Resultado de um exame complementar.</summary>
public enum ExamItemOutcome
{
    Pending,
    Normal,
    Altered,
}
