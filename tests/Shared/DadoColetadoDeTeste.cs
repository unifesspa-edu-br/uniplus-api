namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Monta o item coletado dos testes: sem dizer nada além do dado e da ordem, é um campo booleano de
/// obrigatoriedade <c>Nunca</c>, sem regras, que copia do catálogo a classificação pessoal. Cada método
/// devolve um construtor novo, então um ponto de partida compartilhado não vaza para os demais.
/// </summary>
internal sealed record DadoColetadoDeTeste
{
    private string DadoCodigo { get; init; } = string.Empty;

    private int Ordem { get; init; }

    private string? Rotulo { get; init; }

    private TipoDeCampo Tipo { get; init; } = TipoDeCampo.SimOuNao;

    private Obrigatoriedade Obrigatoriedade { get; init; } = Obrigatoriedade.Nunca;

    private PredicadoDnf? Exibicao { get; init; }

    private IReadOnlyList<RestricaoValor>? Restricoes { get; init; }

    private Impedimento? Impedimento { get; init; }

    private string? Secao { get; init; }

    private FormularioProcesso? Formulario { get; init; }

    private string? Ajuda { get; init; }

    private bool Confirmacao { get; init; }

    private CopiaDoItemNoCatalogo Copia { get; init; } = ProtecaoDoDadoDeTeste.Copia();

    /// <summary>O item do dado na ordem dada, com o rótulo igual ao código do dado até o teste dar outro.</summary>
    public static DadoColetadoDeTeste Coletando(string dadoCodigo, int ordem) => new() { DadoCodigo = dadoCodigo, Ordem = ordem };

    /// <summary>O item igual ao dado, para o teste que o move de seção ou de ordem sem refazê-lo.</summary>
    public static DadoColetadoDeTeste Como(DadoColetado dado) =>
        Coletando(dado.DadoCodigo, dado.Ordem) with
        {
            Rotulo = dado.Rotulo,
            Tipo = dado.TipoDeCampo,
            Obrigatoriedade = dado.Obrigatoriedade,
            Exibicao = dado.Exibicao,
            Restricoes = dado.Restricoes,
            Impedimento = dado.Impedimento,
            Secao = dado.PaginaCodigo,
            Ajuda = dado.Ajuda,
            Confirmacao = dado.PedirConfirmacao,
            Copia = new CopiaDoItemNoCatalogo(
                dado.OrigemValores, dado.Formato, dado.ClassificacaoProtecao, dado.HipoteseLegal, dado.FinalidadeTratamento, dado.Descricao, dado.ComponenteExibicao),
        };

    public DadoColetadoDeTeste ComRotulo(string rotulo) => this with { Rotulo = rotulo };

    public DadoColetadoDeTeste DoTipo(TipoDeCampo tipo) => this with { Tipo = tipo };

    /// <summary>Campo de texto com o formato que o catálogo dá ao dado.</summary>
    public DadoColetadoDeTeste DeTexto(string? formato) => DoTipo(TipoDeCampo.Texto).ComFormato(formato);

    /// <summary>O formato da cópia do catálogo, para o teste em que o tipo do campo vem de fora.</summary>
    public DadoColetadoDeTeste ComFormato(string? formato) => this with { Copia = Copia with { Formato = formato } };

    public DadoColetadoDeTeste ComObrigatoriedade(Obrigatoriedade obrigatoriedade) => this with { Obrigatoriedade = obrigatoriedade };

    public DadoColetadoDeTeste ExibidoQuando(PredicadoDnf? exibicao) => this with { Exibicao = exibicao };

    public DadoColetadoDeTeste ComRestricoes(params IReadOnlyList<RestricaoValor>? restricoes) => this with { Restricoes = restricoes };

    public DadoColetadoDeTeste ComImpedimento(Impedimento impedimento) => this with { Impedimento = impedimento };

    public DadoColetadoDeTeste NaSecao(string? secao) => this with { Secao = secao };

    public DadoColetadoDeTeste NaOrdem(int ordem) => this with { Ordem = ordem };

    /// <summary>O formulário que produz o dado; sem ele, o processo liga o item ao formulário que define.</summary>
    public DadoColetadoDeTeste NoFormulario(FormularioProcesso? formulario) => this with { Formulario = formulario };

    public DadoColetadoDeTeste ComAjuda(string? ajuda) => this with { Ajuda = ajuda };

    public DadoColetadoDeTeste PedindoConfirmacao(bool pedir = true) => this with { Confirmacao = pedir };

    public DadoColetadoDeTeste ComClassificacao(string classificacaoProtecao) => this with { Copia = Copia with { ClassificacaoProtecao = classificacaoProtecao } };

    public DadoColetadoDeTeste ComOrigem(OrigemValoresColeta origem) => this with { Copia = Copia with { OrigemValores = origem } };

    public DadoColetadoDeTeste ComComponente(string? componenteExibicao) => this with { Copia = Copia with { ComponenteExibicao = componenteExibicao } };

    /// <summary>A hipótese legal e a finalidade da cópia do catálogo, para o teste que as faz divergir das de hoje.</summary>
    public DadoColetadoDeTeste ComProtecao(string hipoteseLegal, string finalidade) =>
        this with { Copia = Copia with { HipoteseLegal = hipoteseLegal, FinalidadeTratamento = finalidade } };

    /// <summary>Toda a cópia do catálogo, para o teste que discute a hipótese legal, a finalidade ou a descrição.</summary>
    public DadoColetadoDeTeste ComCopia(CopiaDoItemNoCatalogo copia) => this with { Copia = copia };

    /// <summary>Cria o item pela fábrica, para o teste que olha a recusa.</summary>
    public Result<DadoColetado> Criar() =>
        DadoColetado.Criar(
            DadoCodigo,
            Ordem,
            Secao,
            new ApresentacaoDoCampo(Rotulo ?? DadoCodigo, Tipo, Ajuda, Confirmacao),
            new RegrasDoCampo(Exibicao, Obrigatoriedade, Restricoes ?? [], Impedimento),
            Copia,
            Formulario);

    /// <summary>O item criado, para o teste que parte de um item válido.</summary>
    public DadoColetado Construir() => Criar().Value!;
}
