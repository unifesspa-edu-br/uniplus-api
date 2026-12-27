namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O recurso contra os itens que o edital declara publicar: os prazos já abertos, o que falta para o definitivo e o aviso a quem vai publicar.</summary>
public sealed class RecursoContraOsItensPrevistos(
    IPrazoDeRecursoRepository prazos,
    ConfiguracaoVigenteDoProcesso versoes,
    DireitoDaPessoaDeRecorrer direito,
    IJulgamentosDeRecurso julgamentos)
{
    /// <summary>
    /// O texto do aviso. O prazo de recurso guarda a versão do edital vigente na publicação do resultado.
    /// </summary>
    internal const string NinguemConseguiraRecorrer =
        "O sistema pode não conseguir receber recursos contra este resultado. "
        + "Na classificação, isso acontece quando o cálculo não está ligado à publicação e não é possível identificar quem pode recorrer. "
        + "Antes de publicar, procure a equipe responsável pelo sistema; retificar o edital depois não altera o prazo aberto.";

    internal async Task<Result<RecursosContraOsPreliminares>> LerAsync(
        Guid processoSeletivoId, DateTimeOffset instante, ConfiguracaoPublicada configuracao, CiclosDosItensDoEdital ciclos, CancellationToken cancellationToken)
        => await LerAsync(processoSeletivoId, instante,
            porAto => RecursosContraOsPreliminares.PublicacoesSemPrazoAConferir(configuracao, ciclos, porAto), cancellationToken).ConfigureAwait(false);

    internal async Task<Result<RecursosContraOsPreliminares>> LerAsync(
        Guid processoSeletivoId, DateTimeOffset instante, IEnumerable<IReadOnlyList<AtoDoProcesso>> publicacoes, CancellationToken cancellationToken)
        => await LerAsync(processoSeletivoId, instante,
            porAto => RecursosContraOsPreliminares.PublicacoesSemPrazoAConferir(publicacoes, porAto), cancellationToken).ConfigureAwait(false);

    private async Task<Result<RecursosContraOsPreliminares>> LerAsync(
        Guid processoSeletivoId, DateTimeOffset instante,
        Func<IReadOnlyDictionary<Guid, PrazoDeRecurso>, IReadOnlyList<AtoDoProcesso>> semPrazoAConferir, CancellationToken cancellationToken)
    {
        Dictionary<Guid, PrazoDeRecurso> porAto = await PrazosPorAtoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<(AtoDoProcesso, ConfiguracaoPublicada)>> semPrazo = await LerNaDataDeCadaUmaAsync(
            processoSeletivoId, semPrazoAConferir(porAto), cancellationToken).ConfigureAwait(false);

        IReadOnlyDictionary<Guid, int> semDecisao = await julgamentos
            .ContarRecursosSemDecisaoPorPrazoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);

        return semPrazo.IsFailure
            ? Result<RecursosContraOsPreliminares>.ValidationFailure(semPrazo.Errors)
            : Result<RecursosContraOsPreliminares>.Success(new(
                porAto, RecursosContraOsPreliminares.ComRecursoPrevisto(semPrazo.Value!), semDecisao, instante));
    }

    private async Task<Dictionary<Guid, PrazoDeRecurso>> PrazosPorAtoAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
        (await prazos.ListarDoProcessoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false))
            .ToDictionary(static prazo => prazo.AtoId);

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

    /// <summary>O aviso do item ainda não publicado; nulo quando não cabe recurso ou quando a configuração garante seu recebimento.</summary>
    internal string? AvisoAntesDePublicar(ConfiguracaoPublicada configuracao, Guid itemId) =>
        RecursoContraOResultado.Do(configuracao, itemId) is { } recurso && !direito.RecebeRecurso(configuracao, recurso)
            ? NinguemConseguiraRecorrer
            : null;
}
