namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A posição enviada de cada publicação prevista das fases e etapas que o documento da retificação traz: a configuração as guarda pelo
/// ato e pelo papel, e a recusa de uma conferência aponta o item onde o documento o escreveu.
/// </summary>
public static class OrigemDasPublicacoesDaRetificacao
{
    /// <summary>As posições das publicações; as listas que <paramref name="dasInclusoes"/> já guarda não se repetem.</summary>
    public static OrigemNoDocumento Das(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, OrigemNoDocumento? dasInclusoes = null)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(configuracao);
        return ListasDasPartesNaRetificacao.Origem([.. DasFases(documento, configuracao), .. DasEtapas(documento, configuracao)], dasInclusoes);
    }

    private static IEnumerable<(string Lista, IReadOnlyList<int> Posicoes)> DasFases(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao) =>
        ListasDasPartesNaRetificacao.FasesDoDocumento(documento, configuracao).Select(static par => (
            $"{par.Lugar}.{FaseDeclarada.ListaDosProdutos}",
            Posicoes(OrdemDaConfiguracao.ProdutosDaFase(par.Fase.Produtos), par.Enviada.Publicacoes.Produtos)));

    private static IEnumerable<(string Lista, IReadOnlyList<int> Posicoes)> DasEtapas(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao) =>
        ListasDasPartesNaRetificacao.EtapasDoDocumento(documento, configuracao).Select(static par => (
            $"{par.Lugar}.{EtapaDeclarada.ListaDosProdutos}",
            Posicoes(OrdemDaConfiguracao.ProdutosDaEtapa(par.Etapa.Produtos), par.Enviada.PublicacoesPrevistas)));

    private static IReadOnlyList<int> Posicoes(IEnumerable<IProdutoPublicado> produtos, IReadOnlyList<ProdutoNoDocumento> enviados) =>
        [.. produtos.Select(produto => enviados.FirstOrDefault(enviado => enviado.AtoCodigo == produto.AtoCodigo && enviado.Papel == produto.Papel)
            ?.PosicaoNoDocumento ?? OrigemNoDocumento.SemOrigem)];
}
