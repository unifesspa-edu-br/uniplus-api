namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a conferência feita antes das travas concluiu de um pedido do documento do resultado que pode ser aceito.</summary>
/// <param name="VersaoConfiguracaoId">A versão publicada de onde sai a lista de assinantes.</param>
/// <param name="Fase">A fase do item nessa versão, cuja lista de assinantes é conferida de novo com a trava.</param>
/// <param name="Item">O item do edital, no ciclo da leitura.</param>
/// <param name="ResumoSemAssinantes">O SHA-256 dos dados de que o documento depende, sem quem o assina, que só se sabe com a trava.</param>
internal sealed record PedidoConferido(
    Guid ProcessoId, Guid VersaoConfiguracaoId, UnidadeDaFase Fase, OcorrenciaDoItemDoEdital Item, OrigemDoDocumento Origem,
    string ResumoSemAssinantes);
