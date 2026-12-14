namespace Previta.Application.Abstractions.Messaging;

/// <summary>
/// Porta de entrada (driving port) de um caso de uso. Cada pedido tem exactamente um handler e devolve
/// sempre um <see cref="Common.UseCaseResult{T}"/>: valor, erro de negócio ou erros de validação.
/// </summary>
/// <typeparam name="TResult">Valor devolvido em caso de sucesso.</typeparam>
#pragma warning disable CA1040 // Interface marcadora: o tipo do resultado é a informação que transporta.
public interface IRequest<TResult>;

/// <summary>Pedido que altera estado (CQS).</summary>
public interface ICommand<TResult> : IRequest<TResult>;

/// <summary>Comando sem valor de retorno.</summary>
public interface ICommand : ICommand<Unit>;

/// <summary>Pedido só de leitura (CQS): não altera estado.</summary>
public interface IQuery<TResult> : IRequest<TResult>;
#pragma warning restore CA1040
