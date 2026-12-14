namespace Previta.Application.Notifications.Ports;

/// <summary>
/// Pedido de notificação para o gateway externo (ADR-018).
/// </summary>
/// <remarks>
/// Regra de privacidade (documento mestre, secção 4): uma notificação NUNCA leva conteúdo clínico
/// (diagnósticos, resultados, aptidão com restrições, medicação). Só avisos neutros, por exemplo
/// "Tem um exame agendado para 12/01. Consulte a plataforma.". Prefira modelos (<see cref="TemplateId"/>)
/// revistos no gateway a conteúdo livre.
/// </remarks>
/// <param name="Channel">Canal de entrega.</param>
/// <param name="Recipient">Endereço do destinatário (email, telefone, token de dispositivo ou id de utilizador).</param>
/// <param name="TemplateId">Identificador do modelo no gateway. Obrigatório se não houver <paramref name="Content"/>.</param>
/// <param name="Subject">Assunto (email). Opcional.</param>
/// <param name="Content">Conteúdo livre (sintaxe Handlebars). Obrigatório se não houver <paramref name="TemplateId"/>.</param>
/// <param name="Variables">Variáveis do modelo ou do conteúdo.</param>
/// <param name="ScheduledAt">Se definido e futuro, a entrega é agendada para esse instante.</param>
public sealed record NotificationRequest(
    NotificationChannel Channel,
    string Recipient,
    string? TemplateId = null,
    string? Subject = null,
    string? Content = null,
    IReadOnlyDictionary<string, string>? Variables = null,
    DateTimeOffset? ScheduledAt = null);
