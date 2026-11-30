namespace Unifesspa.UniPlus.Regras.Formularios;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Uma página: o código com que o avaliador a identifica, a exibição da página inteira, os itens e os grupos.</summary>
public sealed record PaginaPortavel(
    string Codigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422); envie [] quando não houver nenhum.")]
    IReadOnlyList<ItemPortavel>? Itens,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422); envie [] quando não houver nenhum.")]
    IReadOnlyList<GrupoPortavel>? Grupos,
    IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? Exibicao = null);

/// <summary>
/// Um campo: o fato que ele produz, as regras — exibição, obrigatoriedade (<c>SEMPRE</c>, <c>NUNCA</c> ou
/// <c>QUANDO</c> com o predicado), restrições de valor e impedimento —, a oferta de valores, quando o
/// campo tem uma — a resposta fora dela não vale —, e o formato do campo de texto, como <c>CPF</c> ou
/// <c>EMAIL</c>, que a resposta tem de atender.
/// </summary>
public sealed record ItemPortavel(
    string FatoCodigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    RegrasDoCampoInput? Regras,
    IReadOnlyList<string>? Oferta = null,
    [property: AceitaCodigosDe<FormatoTexto>] string? Formato = null)
{
    public bool? Multivalorado { get; init; }

    public bool? CampoDeEscolha { get; init; }

    public int? QuantidadeMinimaDeEscolhas { get; init; }

    public int? QuantidadeMaximaDeEscolhas { get; init; }
}

/// <summary>Um grupo repetível: as ocorrências admitidas, a exibição e a obrigatoriedade e os subitens.</summary>
public sealed record GrupoPortavel(
    string Codigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    OcorrenciasDoGrupoInput? Ocorrencias,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    ExibicaoEObrigatoriedadeInput? Regras,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422); envie [] quando não houver nenhum.")]
    IReadOnlyList<ItemPortavel>? Subitens);

/// <summary>Um termo exigido: o código com que o avaliador o identifica, a exibição e a obrigatoriedade.</summary>
public sealed record TermoPortavel(
    string Codigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    ExibicaoEObrigatoriedadeInput? Regras);

/// <summary>
/// As regras de um fato derivado: booleano (alguma regra ativa) ou categórico (a união do que as regras
/// ativas contribuem).
/// </summary>
public sealed record DerivacaoPortavel(string FatoCodigo, bool Booleano, IReadOnlyList<RegraDerivacaoPortavel> Regras);

/// <summary>Uma regra de derivação: quando ela ativa — a lista vazia é a âncora, sempre ativa — e o código que contribui no categórico.</summary>
public sealed record RegraDerivacaoPortavel(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422); envie [] para a regra sempre ativa.")]
    IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? Quando,
    string? Contribui = null);

/// <summary>Um fato agregado sobre um grupo: o fato de membro que ele agrega e a operação, <c>EXISTE</c> ou <c>VALORES_PRESENTES</c>.</summary>
public sealed record AgregadoPortavel(string Codigo, string GrupoCodigo, string FatoDeMembro, [property: AceitaCodigosDe<OperacaoAgregado>] string Operacao);
