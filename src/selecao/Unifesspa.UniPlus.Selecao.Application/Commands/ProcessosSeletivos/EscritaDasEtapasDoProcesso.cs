namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.ProcessosSeletivos.Etapas;
using Domain.ValueObjects;

using Kernel.Results;

using Services;

/// <summary>
/// A escrita das etapas do processo que só olha o payload, sem cadastro nem agregado: a forma de TODAS as etapas
/// e, depois dela, os <c>id</c> repetidos, tudo acumulado na mesma resposta (ADR-0125). Roda antes de qualquer leitura externa — a validação
/// vence o I/O —, para que uma etapa com nome vazio não fique escondida atrás da recusa de catálogo de
/// outra. Também lê uma etapa do payload na forma que o domínio recebe.
/// </summary>
internal static class EscritaDasEtapasDoProcesso
{
    public static Result Conferir(IReadOnlyList<EtapaProcessoInput> etapas)
    {
        List<List<FieldError>> formas = [.. etapas.Select(FormaDaEtapa)];
        IReadOnlyList<FieldError> idsRepetidos = EtapasDoProcesso.RecusasDosIdentificadoresRepetidos(etapas.Select(static etapa => etapa.Id));
        bool pedidoRecusado = idsRepetidos.Count > 0 || formas.Exists(static forma => forma.Count > 0);
        List<FieldError> erros = [.. etapas.SelectMany((etapa, indice) => ComIndice(
            pedidoRecusado ? formas[indice].Concat(PeriodoInvertido(etapa)) : formas[indice], indice)), .. idsRepetidos];

        return erros.Count > 0 ? Result.ValidationFailure(erros) : Result.Success();
    }

    /// <summary>Prefixa o campo de cada erro com a posição da etapa no payload.</summary>
    public static IReadOnlyList<FieldError> ComIndice(IEnumerable<FieldError> erros, int indice) =>
        [.. erros.Select(erro => erro.NoCaminhoDe($"etapas[{indice}]"))];

    /// <summary>
    /// A promessa de parecer individual ausente de cada etapa, no campo da etapa. Não depende de nenhuma outra conferência, e a
    /// definição das etapas a soma às recusas de qualquer passada em que o pedido pare, para que nenhuma a esconda.
    /// </summary>
    public static IReadOnlyList<FieldError> ParecerIndividualAusente(IReadOnlyList<EtapaProcessoInput> etapas) =>
        [.. etapas.SelectMany((etapa, indice) => ComIndice(
            new[] { RecusaDoBooleanoAusente.De(etapa.EmiteParecerIndividual, "emiteParecerIndividual", "Informe se a etapa promete parecer individual.") }.OfType<FieldError>(),
            indice))];

    public static List<ItemDeAvaliacaoDeclarado> ItensDeclarados(EtapaProcessoInput input) =>
        [.. (input.ItensDeAvaliacao ?? []).Select(static i => new ItemDeAvaliacaoDeclarado(i.Id, i.Rotulo ?? string.Empty, i.PontuacaoMaxima))];

    public static List<NivelDeAtendimentoDeclarado> NiveisDeclarados(EtapaProcessoInput input) =>
        [.. (input.EscalaDeAtendimento ?? []).Select(static n => new NivelDeAtendimentoDeclarado(n.Rotulo, n.Fracao, n.Chave))];

    /// <summary>
    /// Como a etapa do payload declara a avaliação da nota, com a forma e a regra de consolidação que a
    /// conferência resolveu; antes de resolvê-las, a conferência da forma passa ambas nulas.
    /// </summary>
    public static DeclaracaoDaAvaliacaoDaEtapa DeclaracaoDaAvaliacao(
        EtapaProcessoInput input, FormaDeAvaliacao? forma, ReferenciaRegra? regraConsolidacao) =>
        new(input.Peso, input.NotaMinima, input.NotaMaxima, input.PassoDoLancamento, forma, regraConsolidacao, NiveisDeclarados(input));

    private static List<FieldError> FormaDaEtapa(EtapaProcessoInput etapa) =>
        ConferenciaDaDeclaracaoDaEtapa.ValidarFormaBasica(
            etapa.Nome, CodigoLidoDoPedido.Ler<CaraterEtapa>(etapa.Carater), etapa.Ordem,
            DeclaracaoDaAvaliacao(etapa, forma: null, regraConsolidacao: null), ItensDeclarados(etapa));

    // Com qualquer recusa desta conferência (forma ou id repetido), o pedido não segue para a conferência do tipo, que é
    // quem recusa o período invertido; por isso ele é somado aqui, para vir junto das outras recusas. Sem recusa,
    // segue adiante e é somado às recusas do tipo, no mesmo lugar de sempre.
    private static IEnumerable<FieldError> PeriodoInvertido(EtapaProcessoInput etapa) =>
        ConferenciaDaDeclaracaoDaEtapa.JanelaInvertida(new JanelaDeTempo(etapa.Inicio, etapa.Fim)) is { } invertida
            ? [new FieldError("fim", invertida)]
            : [];
}
