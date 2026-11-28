namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;

using DTOs;

using Services;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// Lê o processo seletivo com a configuração e o projeta para o contrato REST de leitura. O operador de cada condição sai
/// com o rótulo no sentido da quantidade de valores do dado: a do catálogo, no rascunho, e a que a versão publicada
/// congelou, depois de publicado.
/// </summary>
public static class ObterProcessoSeletivoQueryHandler
{
    public static async Task<Result<ProcessoSeletivoDto>> Handle(
        ObterProcessoSeletivoQuery query,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IFatoCandidatoReader fatoCandidatoReader,
        IRegistroCodecsEnvelope registroCodecs,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);

        ProcessoSeletivo? processo = await processoSeletivoRepository
            .ObterComConfiguracaoAsync(query.Id, cancellationToken)
            .ConfigureAwait(false);
        return processo is null
            ? Result<ProcessoSeletivoDto>.Failure(AcessoAoProcesso.NaoEncontrado())
            : await ProjetarAsync(processo, processoSeletivoRepository, fatoCandidatoReader, registroCodecs, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ProcessoSeletivoDto>> ProjetarAsync(
        ProcessoSeletivo processo,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IFatoCandidatoReader fatoCandidatoReader,
        IRegistroCodecsEnvelope registroCodecs,
        CancellationToken cancellationToken)
    {
        Result<QuantidadesDosDadosCitados> quantidades = await QuantidadesDosDadosDoProcesso
            .DoProcessoAsync(processo, processoSeletivoRepository, fatoCandidatoReader, registroCodecs, cancellationToken)
            .ConfigureAwait(false);
        return quantidades.IsFailure
            ? Result<ProcessoSeletivoDto>.Failure(quantidades.Error!)
            : Result<ProcessoSeletivoDto>.Success(ProjecaoDoProcessoSeletivo.Projetar(processo, quantidades.Value!));
    }
}
