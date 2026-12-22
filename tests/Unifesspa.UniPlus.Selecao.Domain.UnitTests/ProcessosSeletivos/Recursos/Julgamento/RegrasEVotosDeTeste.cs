namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Regras de deliberação válidas e votos escritos em poucas letras.</summary>
internal static class RegrasEVotosDeTeste
{
    internal static RegraDeDeliberacao Regra(
        int integrantes,
        int quorum,
        CriterioDeVotacao criterio,
        EncerramentoDaVotacao encerramento = EncerramentoDaVotacao.PresidenciaNoQuorum,
        ModoDeDeliberacao modo = ModoDeDeliberacao.ColegiadaComVotacao)
    {
        string? desempate = integrantes > 1 ? DesempateDaVotacao.VotoDaPresidencia.Codigo() : null;

        return Criar(modo, integrantes, new(quorum, criterio.Codigo(), desempate, encerramento.Codigo(), null));
    }

    internal static RegraDeDeliberacao TodosOsTitulares(int integrantes) =>
        Regra(integrantes, integrantes, CriterioDeVotacao.MaioriaSimples, EncerramentoDaVotacao.TodosOsTitulares);

    internal static RegraDeDeliberacao Criar(
        ModoDeDeliberacao modo, int integrantes, DeclaracaoDaVotacao votacao, bool? temVicePresidente = null) =>
        RegraDeDeliberacao.Criar(new(modo.Codigo(), integrantes, 0, votacao, TemVicePresidente: temVicePresidente)).Value!;

    internal static RegraDeDeliberacao ComVicePresidencia(int integrantes) => Criar(
        ModoDeDeliberacao.ColegiadaComVotacao,
        integrantes,
        new(
            2, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(),
            EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null),
        temVicePresidente: true);

    /// <summary>Apura com a presidência titular em exercício, tenha ela votado ou não.</summary>
    internal static ResultadoDaContagem Apurar(RegraDeDeliberacao regra, string votos) =>
        ApurarExercendo(regra, Votos(votos), FuncaoNaBanca.Presidencia);

    /// <summary>Apura com a substituição da presidência pelo vice registrada e vigente.</summary>
    internal static ResultadoDaContagem ApurarComViceEmExercicio(RegraDeDeliberacao regra, string votos) =>
        ApurarExercendo(regra, Votos(votos), FuncaoNaBanca.VicePresidencia);

    private static ResultadoDaContagem ApurarExercendo(
        RegraDeDeliberacao regra, IReadOnlyCollection<VotoDoTitular> votos, FuncaoNaBanca exercente)
    {
        Guid exercenteId = votos.FirstOrDefault(voto => voto.Funcao == exercente)?.DesignacaoDoTitularId ?? Guid.CreateVersion7();
        return ContagemDosVotos.Apurar(regra, votos, exercenteId, regra.QuorumExigido);
    }

    /// <summary>
    /// Votos separados por espaço: <c>F</c> é favorável e <c>D</c> é desfavorável; <c>P</c> antes da letra marca o voto da
    /// presidência, e <c>V</c>, o da vice-presidência.
    /// </summary>
    internal static IReadOnlyCollection<VotoDoTitular> Votos(string votos)
    {
        ArgumentNullException.ThrowIfNull(votos);
        return [.. votos.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Voto)];
    }

    private static VotoDoTitular Voto(string letras) => new(
        Guid.CreateVersion7(),
        Funcao(letras[0]),
        letras.EndsWith('F') ? SentidoDoMotivo.Favoravel : SentidoDoMotivo.Desfavoravel);

    private static FuncaoNaBanca Funcao(char primeiraLetra) => primeiraLetra switch
    {
        'P' => FuncaoNaBanca.Presidencia,
        'V' => FuncaoNaBanca.VicePresidencia,
        _ => FuncaoNaBanca.Integrante,
    };
}
