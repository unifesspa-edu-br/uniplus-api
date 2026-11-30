namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A conferência do item do formulário contra o dado do catálogo, uma só para a gravação do item e
/// para a reconferência ao congelar: a coerência do campo e a semântica da pré-condição, do
/// predicado de obrigatoriedade, das restrições e do impedimento contra o vocabulário e os
/// domínios do catálogo. Acumula toda violação independente (ADR-0125).
/// </summary>
internal static class ConferenciaDoItemNoCatalogo
{
    /// <summary>O caminho da exibição do item, onde se aponta a recusa da forma e a da semântica dela.</summary>
    public static readonly string CaminhoDaExibicao = $"{DadoColetadoInput.CaminhoDasRegras}.exibicao";

    private static readonly string RegrasNoItem = $"{DadoColetadoInput.CaminhoDasRegras}.";

    private static readonly (string NasRegras, string NoItemPlano)[] CamposPlanosDoItem =
        [("exibicao", "precondicao"), ("obrigatoriedade.predicado", "predicadoObrigatoriedade")];

    private static readonly string RegrasNoGrupo = $"{GrupoColetadoInput.CaminhoDasRegras}.";

    private static readonly (string NasRegras, string NoGrupoPlano)[] CamposPlanosDoGrupo =
        [("exibicao", "exibicao"), ("obrigatoriedade.predicado", "predicadoObrigatoriedade")];

    /// <summary>A coerência do tipo de campo com domínio, cardinalidade e fonte de valores do dado.</summary>
    public static DomainError? Coerencia(DadoCandidatoView dado, TipoDeCampo tipoDeCampo)
    {
        ArgumentNullException.ThrowIfNull(dado);
        return CoerenciaDoCampo.Validar(dado.Codigo, tipoDeCampo, dado.DominioValor, dado.CardinalidadeValor, dado.FonteValoresValor);
    }

    /// <summary>
    /// A semântica das regras do item contra o catálogo. <paramref name="dadosDaPrecondicao"/> são os
    /// dados que a pré-condição cita, inclusive quando a forma dela foi recusada e não há predicado.
    /// </summary>
    public static List<FieldError> Semantica(
        DadoCandidatoView dado, TipoDeCampo tipoDeCampo, RegrasDoCampo regras, IEnumerable<string> dadosDaPrecondicao, ContextoDoCatalogo contexto)
    {
        ArgumentNullException.ThrowIfNull(dado);
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(dadosDaPrecondicao);
        ArgumentNullException.ThrowIfNull(contexto);
        return
        [
            .. SemanticaDasRegras(dado, tipoDeCampo, regras, contexto).Select(static erro => erro.NoCaminhoDe(DadoColetadoInput.CaminhoDasRegras)),
            .. RecusaDeAtributoDoCandidato(dadosDaPrecondicao.Concat(DadosDasRegrasSemExibicao(regras)), contexto),
        ];
    }

    private static IEnumerable<FieldError> SemanticaDasRegras(DadoCandidatoView dado, TipoDeCampo tipoDeCampo, RegrasDoCampo regras, ContextoDoCatalogo contexto) =>
    [
        .. SemanticaDoPredicado("exibicao", regras.Exibicao, contexto),
        .. SemanticaDoPredicado("obrigatoriedade.predicado", regras.Obrigatoriedade.Predicado, contexto),
        .. ConferenciaNoCatalogo.SemanticaDasRestricoes(
            contexto.DadosDasRegras[dado.Codigo], tipoDeCampo, regras.Restricoes, contexto.DadosDasRegras, contexto.Vocabulario, contexto.DominiosDinamicos),
        .. SemanticaDoPredicado("impedimento.quando", regras.Impedimento?.Quando, contexto),
    ];

    private static IEnumerable<string> DadosDasRegrasSemExibicao(RegrasDoCampo regras) =>
        regras.Obrigatoriedade.DadosCitados
            .Concat(regras.Restricoes.SelectMany(static r => r.DadosCitados))
            .Concat(regras.Impedimento?.DadosCitados ?? []);

    /// <summary>O predicado, quando há, confere com o vocabulário e os domínios do catálogo; a recusa aponta a regra.</summary>
    private static IEnumerable<FieldError> SemanticaDoPredicado(string regra, PredicadoDnf? predicado, ContextoDoCatalogo contexto) =>
        predicado is not null
        && PredicadoDnfValidador.Validar(predicado, contexto.Vocabulario, null, contexto.DominiosDinamicos) is { IsFailure: true } semantica
            ? [new(regra, semantica.Error!)]
            : [];

    /// <summary>As regras não citam atributo do candidato, que não se responde; a recusa é do campo inteiro.</summary>
    private static IEnumerable<FieldError> RecusaDeAtributoDoCandidato(IEnumerable<string> citados, ContextoDoCatalogo contexto) =>
        VocabularioDeDados.CitacaoDeAtributoDoCandidato(citados, contexto.Dados) is { } atributo ? [new(string.Empty, atributo)] : [];

    /// <summary>
    /// A semântica da exibição e da obrigatoriedade do grupo contra o catálogo e a recusa de citar
    /// atributo do candidato, como na gravação do grupo. O campo vazio é o grupo inteiro.
    /// </summary>
    public static List<FieldError> DoGrupo(ExibicaoEObrigatoriedade regras, ContextoDoCatalogo contexto)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(contexto);
        return
        [
            .. SemanticaDoPredicado($"{GrupoColetadoInput.CaminhoDasRegras}.exibicao", regras.Exibicao, contexto),
            .. SemanticaDoPredicado($"{GrupoColetadoInput.CaminhoDasRegras}.obrigatoriedade.predicado", regras.Obrigatoriedade.Predicado, contexto),
            .. RecusaDeAtributoDoCandidato(regras.DadosCitados, contexto),
        ];
    }

    /// <summary>
    /// A conferência do grupo já gravado contra o catálogo de hoje, como em <see cref="DoGrupo"/>; o grupo gravado e o
    /// envelope guardam o grupo plano, e a recusa aponta o campo plano: <c>exibicao</c> e <c>predicadoObrigatoriedade</c>.
    /// </summary>
    public static List<FieldError> DoGrupoGravado(ExibicaoEObrigatoriedade regras, ContextoDoCatalogo contexto) =>
        [.. DoGrupo(regras, contexto).Select(static erro => NoPlano(erro, RegrasNoGrupo, CamposPlanosDoGrupo))];

    private static FieldError NoPlano(FieldError erro, string regrasNaParte, (string NasRegras, string NoPlano)[] camposPlanos) =>
        erro.Field is { } campo && campo.StartsWith(regrasNaParte, StringComparison.Ordinal)
            ? erro with { Field = CampoPlano(campo[regrasNaParte.Length..], camposPlanos) }
            : erro;

    private static string CampoPlano(string nasRegras, (string NasRegras, string NoPlano)[] camposPlanos) =>
        camposPlanos.Where(c => nasRegras.StartsWith(c.NasRegras, StringComparison.Ordinal))
            .Select(c => c.NoPlano + nasRegras[c.NasRegras.Length..])
            .FirstOrDefault(nasRegras);

    /// <summary>
    /// Confere o item já gravado contra o catálogo de hoje. O dado que alguma versão publicada já
    /// coletou só tem o campo conferido: os valores de domínio nunca saem do catálogo, então as
    /// regras dele não são reconferidas. O item gravado e o envelope guardam o item plano, e a
    /// recusa aponta o campo plano: <c>tipoDeCampo</c>, <c>precondicao</c>,
    /// <c>predicadoObrigatoriedade</c>, <c>restricoes</c> e <c>impedimento</c>.
    /// </summary>
    public static List<FieldError> DoItemGravado(DadoColetado item, DadoCandidatoView dado, bool jaColetado, ContextoDoCatalogo contexto)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Coerencia(dado, item.TipoDeCampo) is { } incoerencia)
        {
            return [new("tipoDeCampo", incoerencia)];
        }

        // O dado que a regra cita e o catálogo não tem é recusado adiante pelo gate dos pressupostos,
        // com a causa certa; a semântica do predicado só trocaria a causa.
        if (jaColetado || item.DadosCitados.Any(f => !contexto.Dados.ContainsKey(f)))
        {
            return [];
        }

        return [.. Semantica(dado, item.TipoDeCampo, item.Regras, item.Precondicoes.Select(static c => c.Dado), contexto).Select(static erro => NoPlano(erro, RegrasNoItem, CamposPlanosDoItem))];
    }
}
