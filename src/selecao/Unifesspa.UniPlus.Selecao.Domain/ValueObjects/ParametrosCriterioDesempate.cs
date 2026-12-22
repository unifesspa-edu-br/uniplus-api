namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text.Json;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Parâmetros aplicados de um <see cref="Entities.CriterioDesempate"/> — os
/// parâmetros que quem configura o processo preenche ao aplicar uma regra do
/// <c>regras_do_catalogo</c> (<c>tipo=criterio_desempate</c>), tipados por
/// variante conforme o esquema do documento da configuração. Conjunto fechado de variantes
/// no molde de <c>PredicadoObrigatoriedade</c> (ADR-0058).
/// </summary>
/// <remarks>
/// <para>
/// Forma fechada por design: as 5 variantes espelham as 5 regras semeadas em
/// <c>regras_do_catalogo</c> — <c>DESEMPATE_MAIOR_NOTA_ETAPA</c>,
/// <c>DESEMPATE_MAIOR_IDADE</c>, <c>DESEMPATE_IDOSO</c>,
/// <c>DESEMPATE_CONDICAO_SOBRE_DADO</c> e <c>DESEMPATE_MAIOR_NOTA_AREA_ENEM</c>. Uma
/// regra de desempate nova exige nova variante tipada explícita.
/// </para>
/// <para>
/// <see cref="ParametrosDesempatePredicadoDado"/> reusa literalmente
/// <see cref="CondicaoDnf"/> (ADR-0111) em vez de carregar três
/// strings soltas — fecha o gap que a modelagem da classificação documentava
/// (<c>Dado</c> tipado mas não validado contra o vocabulário fechado de
/// dados do candidato): <c>CriterioDesempate.Criar</c> confere a
/// condição contra o vocabulário resolvido do catálogo <c>dados_do_candidato</c>,
/// fechando a integridade da referência à etapa.
/// </para>
/// </remarks>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$tipo")]
[JsonDerivedType(typeof(ParametrosDesempateMaiorNotaEtapa), "maiorNotaEtapa")]
[JsonDerivedType(typeof(ParametrosDesempateMaiorIdade), "maiorIdade")]
[JsonDerivedType(typeof(ParametrosDesempateIdoso), "idoso")]
[JsonDerivedType(typeof(ParametrosDesempatePredicadoDado), "condicaoSobreDado")]
[JsonDerivedType(typeof(ParametrosDesempateMaiorNotaAreaEnem), "maiorNotaAreaEnem")]
public abstract record ParametrosCriterioDesempate
{
    public abstract RegraDeDesempate RegraCorrespondente();
    internal virtual IEnumerable<FieldError> RecusasDosValores() => [];

    /// <summary>
    /// Os dados do candidato que o critério compara, pelo código. A nota e a data de nascimento não entram: a comparação as
    /// recebe à parte.
    /// </summary>
    internal virtual IEnumerable<string> DadosCitados() => [];
}

/// <summary>Ordena o subgrupo pela nota da etapa referenciada (deve existir no mesmo processo).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ParametrosDesempateMaiorNotaEtapa([property: JsonRequired] Guid EtapaId) : ParametrosCriterioDesempate
{
    public override RegraDeDesempate RegraCorrespondente() => RegraDeDesempate.MaiorNotaNaEtapa;
}

/// <summary>Ordena por data de nascimento — nascido mais cedo vence. Sem parâmetros.</summary>
public sealed record ParametrosDesempateMaiorIdade : ParametrosCriterioDesempate
{
    public override RegraDeDesempate RegraCorrespondente() => RegraDeDesempate.MaiorIdade;
}

/// <summary>Prioriza quem satisfaz <c>FAIXA_ETARIA ≥ IdadeMinima</c> (Lei 10.741/2003 art. 27).</summary>
public sealed record ParametrosDesempateIdoso(int IdadeMinima) : ParametrosCriterioDesempate
{
    internal const string FaixaEtaria = "FAIXA_ETARIA";

    public override RegraDeDesempate RegraCorrespondente() => RegraDeDesempate.Idoso;
    internal override IEnumerable<string> DadosCitados() => [FaixaEtaria];
    internal override IEnumerable<FieldError> RecusasDosValores() => IdadeMinima > 0 ? [] :
        [new("idadeMinima", new DomainError("CriterioDesempate.IdadeMinimaInvalida", "A idade mínima do critério IDOSO deve ser maior que zero."))];
}

/// <summary>Prioriza quem satisfaz a <see cref="CondicaoDnf"/> sobre um dado do candidato (ADR-0111).</summary>
public sealed record ParametrosDesempatePredicadoDado(CondicaoDnf Condicao) : ParametrosCriterioDesempate
{
    public override RegraDeDesempate RegraCorrespondente() => RegraDeDesempate.CondicaoSobreDado;
    internal override IEnumerable<string> DadosCitados() => [Condicao.Dado];

    /// <summary>
    /// A condição a partir do dado, do operador e do valor informados: o que falta é recusado no campo de cada um, e, com os três
    /// presentes, a condição acumula as recusas do dado, do operador e do valor.
    /// </summary>
    public static Result<ParametrosCriterioDesempate> Criar(string? dado, string? operador, JsonElement? valor)
    {
        List<FieldError> ausentes = CamposAusentes(dado, operador, valor);
        if (ausentes.Count > 0 || valor is not { } valorInformado)
        {
            return Result<ParametrosCriterioDesempate>.ValidationFailure(ausentes);
        }

        Result<CondicaoDnf> condicao = CondicaoDnf.CriarInformada(dado, operador, valorInformado);
        return condicao.IsFailure
            ? Result<ParametrosCriterioDesempate>.ValidationFailure(condicao.Errors)
            : Result<ParametrosCriterioDesempate>.Success(new ParametrosDesempatePredicadoDado(condicao.Value!));
    }

    private static List<FieldError> CamposAusentes(string? dado, string? operador, JsonElement? valor) =>
    [
        .. new (string Campo, bool Ausente)[]
        {
            (CondicaoDnf.CampoDado, string.IsNullOrWhiteSpace(dado)),
            (CondicaoDnf.CampoOperador, string.IsNullOrWhiteSpace(operador)),
            (CondicaoDnf.CampoValor, valor is null),
        }
        .Where(static campo => campo.Ausente)
        .Select(static campo => new FieldError(campo.Campo, new DomainError(
            "CriterioDesempate.PredicadoDadoIncompleto",
            $"O critério de desempate por condição sobre dado exige o dado, o operador e o valor para a regra {RegraDeDesempate.CondicaoSobreDado.Codigo()}."))),
    ];

    internal IEnumerable<FieldError> ConferirContraOVocabulario(IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario, IReadOnlySet<string>? coletados)
    {
        Result<PredicadoDnf> predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, Condicao)]);
        DomainError? recusa = predicado.IsFailure ? predicado.Error : PredicadoDnfValidador.Validar(predicado.Value!, vocabulario, coletados).Error;
        return recusa is null ? [] : [new(CampoDaRecusa(recusa), recusa)];
    }
    private static string CampoDaRecusa(DomainError erro) => erro.Code switch
    {
        PredicadoDnfErrorCodes.OperadorIncompativelComDominio => "operador",
        PredicadoDnfErrorCodes.ValorIncompativelComTipo or PredicadoDnfErrorCodes.ValorForaDoDominio => "valor",
        _ => "dado",
    };
}

/// <summary>
/// Ordena pela maior nota numa área do ENEM, percorrendo <see cref="Areas"/> na ordem
/// declarada: o empate que resta numa área passa à seguinte.
/// </summary>
/// <remarks>
/// <para>
/// Guarda só o código de cada área. O rótulo vem da cópia do Peso por Área congelada na
/// classificação do processo, a única fonte de área no Seleção.
/// </para>
/// <para>
/// A lista é copiada na construção: validada a ordem, quem a entregou não pode mais mudá-la
/// por baixo do critério. A igualdade é pelo conteúdo, na ordem, como a das variantes de
/// valor escalar.
/// </para>
/// </remarks>
public sealed record ParametrosDesempateMaiorNotaAreaEnem : ParametrosCriterioDesempate
{
    public const int AreasMaximo = 20;
    public override RegraDeDesempate RegraCorrespondente() => RegraDeDesempate.MaiorNotaPorAreaDoEnem;
    internal override IEnumerable<FieldError> RecusasDosValores() => ConferirAreas().Erros;
    internal (List<FieldError> Erros, List<(int Indice, string Codigo)> BemFormadas) ConferirAreas() => Areas.Count switch
    {
        0 => ([RecusaDaOrdem(DesempatePorAreaEnemErrorCodes.AreasObrigatorias, "O critério de desempate por área do ENEM exige ao menos uma área na ordem.")], []),
        > AreasMaximo => ([RecusaDaOrdem(DesempatePorAreaEnemErrorCodes.AreasEmExcesso, $"A ordem de desempate por área do ENEM admite no máximo {AreasMaximo} áreas.")], []),
        _ => ConferirCadaArea(),
    };
    private (List<FieldError> Erros, List<(int Indice, string Codigo)> BemFormadas) ConferirCadaArea()
    {
        List<FieldError> erros = [];
        List<(int Indice, string Codigo)> bemFormadas = [];
        for (int indice = 0; indice < Areas.Count; indice++)
        {
            string codigo = Areas[indice];
            FieldError? recusa = RecusaDaArea(indice, codigo);
            if (recusa is not null) { erros.Add(recusa); }
            else { bemFormadas.Add((indice, codigo)); }
        }
        return (erros, bemFormadas);
    }
    private FieldError? RecusaDaArea(int indice, string codigo) => !FormaDoCodigoDeAreaCitada.Aceita(codigo)
        ? new($"areas[{indice}]", new DomainError(DesempatePorAreaEnemErrorCodes.AreaInvalida, $"Cada área da ordem de desempate é {FormaDoCodigoDeAreaCitada.Descricao}."))
        : Areas.Take(indice).Contains(codigo, StringComparer.Ordinal)
            ? new($"areas[{indice}]", new DomainError(DesempatePorAreaEnemErrorCodes.AreaRepetida, "Cada área aparece uma só vez na ordem de desempate.")) : null;
    private static FieldError RecusaDaOrdem(string codigo, string mensagem) => new("areas", new DomainError(codigo, mensagem));

    public ParametrosDesempateMaiorNotaAreaEnem(IReadOnlyList<string> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);
        Areas = Array.AsReadOnly([.. areas]);
    }

    public IReadOnlyList<string> Areas { get; }

    public bool Equals(ParametrosDesempateMaiorNotaAreaEnem? other) =>
        other is not null && Areas.SequenceEqual(other.Areas, StringComparer.Ordinal);

    public override int GetHashCode()
    {
        HashCode hash = default;
        foreach (string area in Areas)
        {
            hash.Add(area, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
}
