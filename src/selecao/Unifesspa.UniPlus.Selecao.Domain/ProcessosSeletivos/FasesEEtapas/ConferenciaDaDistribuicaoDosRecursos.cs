namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

/// <summary>
/// Como o recurso chega a quem o decide sozinho: a forma de atribuição, obrigatória na banca de recurso sem votação; o critério
/// de atribuição, que só essa banca declara; e a contradição entre preferir quem avaliou e impedi-lo de julgar. Uma conferência
/// não interrompe as outras e, em cada uma, as fases saem antes das etapas.
/// </summary>
public static class ConferenciaDaDistribuicaoDosRecursos
{
    private const string CampoDaForma = "formaDeAtribuicaoAosAvaliadores";
    private const string CampoDoCriterio = "criterioDeAtribuicaoDoRecurso";

    public static IReadOnlyList<FieldError> Conferir(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);

        BancaNoLugar[] bancas = [.. DasFases(cronograma), .. DasEtapas(etapas)];
        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens = QuemJulgaORecurso.Itens(cronograma, etapas);

        return
        [
            .. bancas.Where(lugar => SemFormaDeAtribuicao(lugar.Banca, itens)).Select(static lugar => lugar.Recusa(CampoDaForma, FormaObrigatoria(lugar.Banca))),
            .. bancas.Where(static lugar => CriterioNaoSeAplica(lugar.Banca)).Select(static lugar => lugar.Recusa(CampoDoCriterio, NaoSeAplica(lugar.Banca))),
            .. bancas.Where(static lugar => PrefereEImpedeQuemAvaliou(lugar.Banca)).Select(static lugar => lugar.Recusa(CampoDoCriterio, IncompativelComImpedimento(lugar.Banca))),
        ];
    }

    internal static Veredicto NoPainel(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        Veredicto.Com(Conferir(cronograma, etapas), ConferenciaDasBancas.DeliberacaoIndeterminada(cronograma, etapas));

    private static bool SemFormaDeAtribuicao(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens) =>
        banca is { SemVotacaoDoRecurso: true, Distribuicao.FormaDeAtribuicaoAosAvaliadores: null }
        && VotacaoDaBancaDeRecursos.Da(banca, itens) == VotacaoDaBancaDeRecursos.Situacao.Dispensada;

    // A banca sem regra de deliberação já é recusada pela falta dela, e não se sabe se decide sem votação.
    private static bool CriterioNaoSeAplica(BancaDeclarada banca) =>
        banca is { Distribuicao.CriterioDeAtribuicaoDoRecurso: not null, Regra: not null }
        && !(banca.Tipo.JulgaAPrimeiraInstancia && banca.SemVotacaoDoRecurso);

    private static bool PrefereEImpedeQuemAvaliou(BancaDeclarada banca) =>
        banca is { Distribuicao.CriterioDeAtribuicaoDoRecurso: CriterioDeAtribuicaoDoRecurso.PreferirQuemAvaliou, ImpedeQuemAvaliouDeJulgarORecurso: true };

    private static DomainError FormaObrigatoria(BancaDeclarada banca) => new(
        BancaErrorCodes.FormaDeAtribuicaoObrigatoria,
        $"A banca \"{banca.Citacao}\" decide o recurso por ato individual, sem votação, e não informa como os recursos chegam aos avaliadores. Informe a forma de atribuição.");

    private static DomainError NaoSeAplica(BancaDeclarada banca) => new(
        BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica,
        $"A banca \"{banca.Citacao}\" informa o critério de atribuição do recurso, que só se aplica à banca de recurso da 1ª instância que decide por ato individual, sem votação. Retire o critério.");

    private static DomainError IncompativelComImpedimento(BancaDeclarada banca) => new(
        BancaErrorCodes.CriterioDeAtribuicaoIncompativelComImpedimento,
        $"A banca \"{banca.Citacao}\" prefere quem avaliou e, ao mesmo tempo, impede quem avaliou de julgar o recurso. Mude o critério ou retire o impedimento.");

    private static IEnumerable<BancaNoLugar> DasFases(CronogramaDoProcesso cronograma) =>
        cronograma.Fases.SelectMany(static (fase, posicao) => fase.Bancas.Declaradas.Select(banca => new BancaNoLugar(
            banca, (campo, erro) => CronogramaDoProcesso.NaFase(posicao, $"{FaseDeclarada.ListaDasBancasRequeridas}[{banca.Posicao}].{campo}", erro))));

    private static IEnumerable<BancaNoLugar> DasEtapas(EtapasDoProcesso etapas) =>
        etapas.Etapas.SelectMany(static (etapa, posicao) => etapa.Bancas.Declaradas.Select(banca => new BancaNoLugar(
            banca, (campo, erro) => EtapasDoProcesso.NaEtapa(posicao, $"{EtapaDeclarada.ListaDasBancas}[{banca.Posicao}].{campo}", erro))));

    private sealed record BancaNoLugar(BancaDeclarada Banca, Func<string, DomainError, FieldError> Recusa);
}
