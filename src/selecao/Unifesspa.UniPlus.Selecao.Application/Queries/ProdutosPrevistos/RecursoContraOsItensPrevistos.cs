namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O recurso contra os itens que o edital declara publicar: os prazos já abertos e o que falta para o definitivo.</summary>
public sealed class RecursoContraOsItensPrevistos(
    IPrazoDeRecursoRepository prazos,
    ConfiguracaoVigenteDoProcesso versoes)
{
    internal async Task<Result<RecursosContraOsPreliminares>> LerAsync(
        Guid processoSeletivoId, DateTimeOffset instante, ConfiguracaoPublicada configuracao, CiclosDosItensDoEdital ciclos, CancellationToken cancellationToken)
    {
        IReadOnlyList<PrazoDeRecurso> abertos = await prazos.ListarDoProcessoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, PrazoDeRecurso> porAto = abertos.ToDictionary(static prazo => prazo.AtoId);
        Result<IReadOnlyList<(AtoDoProcesso, ConfiguracaoPublicada)>> semPrazo = await LerNaDataDeCadaUmaAsync(
            processoSeletivoId, RecursosContraOsPreliminares.PublicacoesSemPrazoAConferir(configuracao, ciclos, porAto), cancellationToken).ConfigureAwait(false);

        return semPrazo.IsFailure
            ? Result<RecursosContraOsPreliminares>.ValidationFailure(semPrazo.Errors)
            : Result<RecursosContraOsPreliminares>.Success(new(
                porAto, RecursosContraOsPreliminares.ComRecursoPrevisto(semPrazo.Value!), instante));
    }

    /// <summary>
    /// Cada publicação com a versão que vigorava na data dela, a única que diz se o recurso estava previsto. A versão que não se
    /// lê encerra a leitura com o erro dela.
    /// </summary>
    private async Task<Result<IReadOnlyList<(AtoDoProcesso, ConfiguracaoPublicada)>>> LerNaDataDeCadaUmaAsync(
        Guid processoSeletivoId, IReadOnlyList<AtoDoProcesso> publicacoes, CancellationToken cancellationToken)
    {
        List<(AtoDoProcesso, ConfiguracaoPublicada)> lidas = [];
        foreach (AtoDoProcesso ato in publicacoes)
        {
            Result<ConfiguracaoVigente> daData = await versoes.LerAsync(processoSeletivoId, ato.PublicadoEm, cancellationToken).ConfigureAwait(false);
            if (daData.IsFailure)
            {
                return Result<IReadOnlyList<(AtoDoProcesso, ConfiguracaoPublicada)>>.ValidationFailure(daData.Errors);
            }

            lidas.Add((ato, daData.Value!.Configuracao));
        }

        return Result<IReadOnlyList<(AtoDoProcesso, ConfiguracaoPublicada)>>.Success(lidas);
    }
}
