namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Liga a configuração de cada dado, guardada em duas coleções da raiz (as opções e os limites de escolhas), ao valor
/// <see cref="OpcoesDoDado"/>, e calcula a substituição integral da configuração de um dado.
/// </summary>
internal static class ConfiguracaoDasOpcoes
{
    /// <summary>Um valor por dado com opções ou limites, na ordem em que o dado aparece; as opções na ordem declarada.</summary>
    internal static IReadOnlyList<OpcoesDoDado> Agrupar(IReadOnlyList<OpcaoDoDado> opcoes, IReadOnlyList<LimitesDeEscolhasDoDado> limites)
    {
        IEnumerable<string> dados = opcoes.Select(static o => o.DadoCodigo).Concat(limites.Select(static l => l.CodigoDoDado)).Distinct(StringComparer.Ordinal);
        return [.. dados.Select(dado => Montar(dado, opcoes, limites.FirstOrDefault(l => string.Equals(l.CodigoDoDado, dado, StringComparison.Ordinal))))];
    }

    /// <summary>Os limites de cada dado que declara ao menos uma quantidade.</summary>
    internal static IEnumerable<LimitesDeEscolhasDoDado> LimitesDeclarados(IEnumerable<OpcoesDoDado> configuracoes) =>
        configuracoes
            .Where(static c => c.QuantidadeMinimaDeEscolhas is not null || c.QuantidadeMaximaDeEscolhas is not null)
            .Select(static c => LimitesDeEscolhasDoDado.Criar(c.DadoCodigo, c.QuantidadeMinimaDeEscolhas, c.QuantidadeMaximaDeEscolhas));

    /// <summary>A troca das opções e dos limites do dado pelas propostas, ou todas as recusas, sem efeito.</summary>
    internal static Result<MudancaDaConfiguracao> Planejar(
        ConfiguracaoDeclarada configuracao, OpcoesDoDado proposta, DadoDoCatalogoParaOpcoes? dado, CatalogoDeLeiautesDoInep leiautes,
        IReadOnlyList<OpcaoDoDado> opcoesAtuais, IReadOnlyList<LimitesDeEscolhasDoDado> limitesAtuais, IReadOnlyList<RecusaDeUmaParte> recusasDeForma)
    {
        IReadOnlyList<FieldError> recusas = RegrasDasOpcoesDoDado.RecusasDaConfiguracao(configuracao, proposta, dado, leiautes, recusasDeForma);
        return recusas.Count > 0
            ? Result<MudancaDaConfiguracao>.ValidationFailure(recusas)
            : Result<MudancaDaConfiguracao>.Success(new MudancaDaConfiguracao
            {
                OpcoesDeclaradas = Troca.Substituindo(opcoesAtuais.Where(o => DoDado(o.DadoCodigo, proposta)), Ordenadas(proposta)),
                LimitesDeEscolhas = Troca.Substituindo(limitesAtuais.Where(l => DoDado(l.CodigoDoDado, proposta)), LimitesDeclarados([proposta])),
            });
    }

    private static OpcoesDoDado Montar(string dado, IReadOnlyList<OpcaoDoDado> opcoes, LimitesDeEscolhasDoDado? limites) => new(
        dado,
        [.. opcoes.Where(o => string.Equals(o.DadoCodigo, dado, StringComparison.Ordinal)).OrderBy(static o => o.Ordem)],
        limites?.QuantidadeMinimaDeEscolhas,
        limites?.QuantidadeMaximaDeEscolhas);

    /// <summary>As opções propostas, do dado da gravação e com a ordem pela posição recebida.</summary>
    private static IEnumerable<OpcaoDoDado> Ordenadas(OpcoesDoDado proposta) =>
        proposta.Opcoes.Select((opcao, posicao) => OpcaoDoDado.Criar(proposta.DadoCodigo, opcao.Codigo, opcao.Rotulo, posicao).Value!);

    private static bool DoDado(string dadoCodigo, OpcoesDoDado proposta) => string.Equals(dadoCodigo, proposta.DadoCodigo, StringComparison.Ordinal);
}
