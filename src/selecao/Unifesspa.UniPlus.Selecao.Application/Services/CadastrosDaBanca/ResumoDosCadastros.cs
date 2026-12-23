namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Resume os cadastros que a pessoa vê. As regras de cada chamada são as da versão que ela segue, e não as da vigente.</summary>
public sealed class ResumoDosCadastros(ICadastrosDaBancaReader reader, ConfiguracaoVigenteDoProcesso configuracoes)
{
    internal async Task<ResumoDosCadastrosDto> ResumirAsync(Guid processoId, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        IReadOnlyList<OrigemDosCadastros> origens = await reader.ListarOrigensAsync(leitor.Visiveis, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(
            configuracoes, processoId, origens.Select(static origem => origem.VersaoConfiguracaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> emAnalise = await reader.ContarEmAnaliseAsync([leitor.DesignacaoId], cancellationToken).ConfigureAwait(false);
        return new(emAnalise.GetValueOrDefault(leitor.DesignacaoId), leitor.Conduz, Modalidades(origens, versoes),
            [.. EmOrdemDeNumero(origens)
                .Select(origem => Chamada(origem, BancaQueAnalisaCadastros.QueDistribui(versoes[origem.VersaoConfiguracaoId].Configuracao, leitor.BancaId)))]);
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

    private static ChamadaNoResumoDto Chamada(OrigemDosCadastros origem, BancaDaEtapa? banca) =>
        new(origem.ChamadaId, origem.NumeroDaChamada.Valor, PermiteAssumir(banca), banca?.Distribuicao.LimiteDeCadastrosPorAvaliador);

    /// <summary>
    /// Se quem avalia pode assumir os cadastros disponíveis da chamada, pela mesma regra que recusa o pedido de assumir. O limite por pessoa
    /// não entra: ele depende de quantos cadastros ela já tem.
    /// </summary>
    private static bool PermiteAssumir(BancaDaEtapa? banca) => banca is not null && banca.Distribuicao.RecusaDaFormaAoAssumir() is null;
}
