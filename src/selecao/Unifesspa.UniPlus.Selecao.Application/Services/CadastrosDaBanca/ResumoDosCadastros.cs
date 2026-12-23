namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Resume os cadastros da banca. As regras de cada chamada são as da versão que ela segue, e não as da vigente.</summary>
public sealed class ResumoDosCadastros(ICadastrosDaBancaReader reader, ConfiguracaoVigenteDoProcesso configuracoes,
    InicioDaAnaliseDaConvocacao inicioDaAnalise, TimeProvider relogio)
{
    internal async Task<Result<ResumoDosCadastrosDto>> ResumirAsync(Guid processoId, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        IReadOnlyList<OrigemDosCadastros> origens = await reader.ListarOrigensAsync(leitor.Visiveis, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyDictionary<Guid, InicioDaAnalise>> inicios = await inicioDaAnalise.LerDasChamadasAsync(
            processoId, [.. origens.Select(static origem => origem.ChamadaId)], relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return inicios.IsFailure
            ? Result<ResumoDosCadastrosDto>.Failure(inicios.Error!)
            : Result<ResumoDosCadastrosDto>.Success(
                await MontarAsync(processoId, leitor, origens, inicios.Value!, cancellationToken).ConfigureAwait(false));
    }

    private async Task<ResumoDosCadastrosDto> MontarAsync(Guid processoId, LeitorDosCadastros leitor, IReadOnlyList<OrigemDosCadastros> origens,
        IReadOnlyDictionary<Guid, InicioDaAnalise> inicios, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(
            configuracoes, processoId, origens.Select(static origem => origem.VersaoConfiguracaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> emAnalise = await reader.ContarEmAnaliseAsync([leitor.DesignacaoId], cancellationToken).ConfigureAwait(false);
        return new(emAnalise.GetValueOrDefault(leitor.DesignacaoId), leitor.Conduz, Modalidades(origens, versoes),
            [.. EmOrdemDeNumero(origens).Select(origem => Chamada(origem,
                versoes[origem.VersaoConfiguracaoId].Configuracao, leitor.BancaId, inicios[origem.ChamadaId]))]);
    }

    private static IOrderedEnumerable<OrigemDosCadastros> EmOrdemDeNumero(IReadOnlyList<OrigemDosCadastros> origens) =>
        origens.DistinctBy(static origem => origem.ChamadaId)
            .OrderBy(static origem => origem.NumeroDaChamada.Valor)
            .ThenBy(static origem => origem.ChamadaId);

    /// <summary>A modalidade que aparece em mais de uma versão leva o nome da versão mais recente.</summary>
    private static ModalidadeDoCadastroDto[] Modalidades(
        IReadOnlyList<OrigemDosCadastros> origens, IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes) =>
        [.. origens.OrderByDescending(origem => versoes[origem.VersaoConfiguracaoId].NumeroDaVersao)
            .DistinctBy(static origem => origem.Modalidade, StringComparer.Ordinal)
            .OrderBy(static origem => origem.Modalidade, StringComparer.Ordinal)
            .Select(origem => ModalidadesDaVersao.Projetar(versoes[origem.VersaoConfiguracaoId], origem.Modalidade))];

    // Assumir e o limite são só da banca em que cada cadastro fica com uma pessoa; o dia em que a análise começa vale também para a que vota.
    private static ChamadaNoResumoDto Chamada(
        OrigemDosCadastros origem, ConfiguracaoPublicada configuracao, Guid bancaId, InicioDaAnalise inicio)
    {
        BancaDaEtapa? queDistribui = BancaEmQueSeAssumeCadastro.Buscar(configuracao, bancaId);
        bool analisa = BancaQueAnalisaCadastros.QueAnalisa(configuracao, bancaId) is not null;
        return new(origem.ChamadaId, origem.NumeroDaChamada.Valor, PermiteAssumir(queDistribui, inicio),
            queDistribui?.Distribuicao.LimiteDeCadastrosPorAvaliador, analisa ? inicio.PrimeiroDia : null);
    }

    /// <summary>
    /// Se quem avalia pode assumir os cadastros disponíveis da chamada, pelas mesmas regras que recusam o pedido de assumir. O limite por pessoa
    /// não entra: ele depende de quantos cadastros ela já tem.
    /// </summary>
    private static bool PermiteAssumir(BancaDaEtapa? banca, InicioDaAnalise inicio) =>
        banca is not null && inicio.RecusaPara(banca) is null && banca.Distribuicao.RecusaDaFormaAoAssumir() is null;
}
