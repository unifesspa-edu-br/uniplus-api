namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Serializacao;

/// <summary>
/// Monta o item do formulário na forma de entrada dos testes: sem dizer nada além do dado e da ordem, é um
/// campo booleano de rótulo igual ao código, sempre obrigatório, sem exibição, restrição nem impedimento.
/// Cada método devolve um construtor novo, então um ponto de partida compartilhado não vaza para os demais.
/// </summary>
internal sealed record EntradaDoDadoColetadoDeTeste
{
    private string DadoCodigo { get; init; } = string.Empty;

    private int Ordem { get; init; }

    private string? Secao { get; init; }

    private string? Rotulo { get; init; }

    private string? Tipo { get; init; } = "SIM_OU_NAO";

    private string? Ajuda { get; init; }

    private bool Confirmacao { get; init; }

    private bool TemApresentacao { get; init; } = true;

    private IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? Exibicao { get; init; }

    private string? TipoDaObrigatoriedade { get; init; } = TipoObrigatoriedade.Sempre.Codigo();

    private IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? PredicadoDaObrigatoriedade { get; init; }

    private IReadOnlyList<RestricaoValorInput>? Restricoes { get; init; }

    private ImpedimentoInput? Impedimento { get; init; }

    private bool TemRegras { get; init; } = true;

    /// <summary>O item do dado na ordem dada, com o rótulo igual ao código do dado até o teste dar outro.</summary>
    public static EntradaDoDadoColetadoDeTeste Coletando(string dadoCodigo, int ordem = 0) => new() { DadoCodigo = dadoCodigo, Ordem = ordem };

    public EntradaDoDadoColetadoDeTeste ComRotulo(string? rotulo) => this with { Rotulo = rotulo };

    /// <summary>O código do tipo de campo, como o pedido o informa; nulo é o tipo ausente.</summary>
    public EntradaDoDadoColetadoDeTeste DoTipo(string? tipoDeCampo) => this with { Tipo = tipoDeCampo };

    public EntradaDoDadoColetadoDeTeste ComAjuda(string? ajuda) => this with { Ajuda = ajuda };

    public EntradaDoDadoColetadoDeTeste PedindoConfirmacao(bool pedir = true) => this with { Confirmacao = pedir };

    public EntradaDoDadoColetadoDeTeste ExibidoQuando(IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? exibicao) => this with { Exibicao = exibicao };

    /// <summary>O token da obrigatoriedade e, quando é <c>QUANDO</c>, o predicado dela.</summary>
    public EntradaDoDadoColetadoDeTeste ComObrigatoriedade(
        string? tipo, IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? predicado = null) =>
        this with { TipoDaObrigatoriedade = tipo, PredicadoDaObrigatoriedade = predicado };

    public EntradaDoDadoColetadoDeTeste ComRestricoes(params IReadOnlyList<RestricaoValorInput>? restricoes) => this with { Restricoes = restricoes };

    public EntradaDoDadoColetadoDeTeste ComImpedimento(ImpedimentoInput? impedimento) => this with { Impedimento = impedimento };

    public EntradaDoDadoColetadoDeTeste NaSecao(string? secao) => this with { Secao = secao };

    /// <summary>O item sem a apresentação, como o pedido que a omite.</summary>
    public EntradaDoDadoColetadoDeTeste SemApresentacao() => this with { TemApresentacao = false };

    /// <summary>O item sem as regras, como o pedido que as omite.</summary>
    public EntradaDoDadoColetadoDeTeste SemRegras() => this with { TemRegras = false };

    public DadoColetadoInput Construir() => new(
        DadoCodigo,
        Ordem,
        TemApresentacao ? new ApresentacaoDoCampoInput(Rotulo ?? DadoCodigo, Tipo, Ajuda, Confirmacao) : null,
        TemRegras ? new RegrasDoCampoInput(new ObrigatoriedadeInput(TipoDaObrigatoriedade, PredicadoDaObrigatoriedade), Exibicao, Restricoes, Impedimento) : null,
        Secao);
}
