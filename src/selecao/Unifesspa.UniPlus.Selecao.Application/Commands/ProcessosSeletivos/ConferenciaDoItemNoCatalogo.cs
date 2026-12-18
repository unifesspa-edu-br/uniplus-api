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
    /// A semântica das regras do item contra o vocabulário e os domínios do catálogo.
    /// </summary>
    public static List<FieldError> Semantica(
        DadoCandidatoView? dado, TipoDeCampo? tipoDeCampo, RegrasLidasDoCampo regras, ContextoDoCatalogo contexto)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(contexto);
        return
        [
            .. SemanticaDasRegras(dado, tipoDeCampo, regras, contexto).Select(static erro => erro.NoCaminhoDe(DadoColetadoInput.CaminhoDasRegras)),
        ];
    }

    private static IEnumerable<FieldError> SemanticaDasRegras(DadoCandidatoView? dado, TipoDeCampo? tipoDeCampo, RegrasLidasDoCampo regras, ContextoDoCatalogo contexto) =>
    [
        .. SemanticaDoPredicado("exibicao", regras.Exibicao, contexto),
        .. SemanticaDoPredicado("obrigatoriedade.predicado", regras.PredicadoDaObrigatoriedadeParaConferencia, contexto),
        .. Restricoes(dado, tipoDeCampo, regras, contexto),
        .. SemanticaDoPredicado("impedimento.quando", regras.QuandoDoImpedimentoParaConferencia, contexto),
    ];

    private static IEnumerable<FieldError> Restricoes(DadoCandidatoView? dado, TipoDeCampo? tipo,
        RegrasLidasDoCampo regras, ContextoDoCatalogo contexto) =>
        ConferenciaNoCatalogo.SemanticaDasRestricoes(
            dado is not null ? contexto.DadosDasRegras.GetValueOrDefault(dado.Codigo) : null,
            tipo, regras, contexto.DadosDasRegras, contexto.Vocabulario, contexto.DominiosDinamicos, contexto.ListasVaziasJaGravadas);

    /// <summary>O predicado, quando há, confere com o vocabulário e os domínios do catálogo; cada recusa aponta a condição.</summary>
    internal static IEnumerable<FieldError> SemanticaDoPredicado(string caminho, PredicadoDnf? predicado, ContextoDoCatalogo contexto)
    {
        if (predicado is null) return [];
        Result resultado = PredicadoDnfValidador.Validar(predicado, contexto.Vocabulario, null, contexto.DominiosDinamicos, contexto.ListasVaziasJaGravadas);
        return resultado.Errors.Select(erro => erro.NoCaminhoDe(caminho) with { Origem = CodigoDoDado(erro.Origem) });
    }

    internal static string? CodigoDoDado(string? causa) => causa?.Split('=', 2)[0];

    /// <summary>
    /// A semântica da exibição e da obrigatoriedade do grupo contra o catálogo.
    /// </summary>
    public static List<FieldError> DoGrupo(PredicadoDnf? exibicao, PredicadoDnf? predicadoDaObrigatoriedade, ContextoDoCatalogo contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        return
        [
            .. SemanticaDoPredicado($"{GrupoColetadoInput.CaminhoDasRegras}.exibicao", exibicao, contexto),
            .. SemanticaDoPredicado($"{GrupoColetadoInput.CaminhoDasRegras}.obrigatoriedade.predicado", predicadoDaObrigatoriedade, contexto),
        ];
    }

    /// <summary>
    /// A conferência do grupo já gravado contra o catálogo de hoje, como em <see cref="DoGrupo"/>; o grupo gravado e o
    /// envelope guardam o grupo plano, e a recusa aponta o campo plano: <c>exibicao</c> e <c>predicadoObrigatoriedade</c>.
    /// </summary>
    public static List<FieldError> DoGrupoGravado(ExibicaoEObrigatoriedade regras, ContextoDoCatalogo contexto) =>
        [.. DoGrupo(regras.Exibicao, regras.Obrigatoriedade.Predicado, contexto.ComTudoJaGravado()).Select(static erro => NoPlano(erro, RegrasNoGrupo, CamposPlanosDoGrupo))];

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
        DomainError? incoerencia = Coerencia(dado, item.TipoDeCampo);
        List<FieldError> erros = incoerencia is null ? [] : [new("tipoDeCampo", incoerencia)];
        if (jaColetado || CitaDadoAusenteDoCatalogo(item, contexto))
        {
            return erros;
        }

        erros.AddRange(Semantica(dado, item.TipoDeCampo, RegrasLidasDoCampo.De(item.Regras), contexto.ComTudoJaGravado())
            .Select(static erro => NoPlano(erro, RegrasNoItem, CamposPlanosDoItem)));
        return erros;
    }

    private static bool CitaDadoAusenteDoCatalogo(DadoColetado item, ContextoDoCatalogo contexto) =>
        item.DadosCitados.Any(f => !contexto.Dados.ContainsKey(f));
}
