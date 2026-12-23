namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê o que diz se uma confirmação do fim da importação das notas ainda vale.</summary>
public interface ILeitorDosDadosAtuaisDaImportacaoDasNotas
{
    /// <summary>
    /// Os instantes em que o sistema registrou o último arquivo do INEP recebido, a última decisão de conflito e o último envio gerado na
    /// etapa, de todas as edições.
    /// </summary>
    /// <param name="fimDasInscricoes">O fim do período de inscrições na versão vigente, que não se lê do banco.</param>
    Task<DadosAtuaisDaImportacaoDasNotas> LerAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, DateTimeOffset fimDasInscricoes, CancellationToken cancellationToken = default);
}
