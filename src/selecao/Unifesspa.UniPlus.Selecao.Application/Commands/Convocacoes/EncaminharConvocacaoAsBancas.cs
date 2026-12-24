namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

/// <summary>
/// Pede que uma convocação vá às bancas das análises a que ela já pode ir. Só leva identificadores e não cita a banca, que é
/// escolhida no consumo. Repetir o pedido não gera outro encaminhamento.
/// </summary>
public sealed record EncaminharConvocacaoAsBancas(Guid ProcessoSeletivoId, Guid InscricaoId, Guid ConvocacaoId);
