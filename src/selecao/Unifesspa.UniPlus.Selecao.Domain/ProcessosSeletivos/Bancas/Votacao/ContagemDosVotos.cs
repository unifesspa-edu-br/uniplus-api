namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using System.Diagnostics;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Conta os votos de uma votação pela regra de deliberação publicada com a banca (UNI-REQ-0275). Vale para as bancas com
/// votação, só para as regras que <see cref="Atende"/> aceita. Por maioria simples ou absoluta, sem maioria a regra desempata
/// pelo voto da presidência ou manda votar de novo.
/// <para>
/// Por unanimidade, contam os votos registrados, atingido o quórum: todos no mesmo sentido decidem. Divididos, inclusive em
/// empate, vale o que o edital declara para quando não há unanimidade, e o voto da presidência não desempata nem é exigido.
/// </para>
/// <para>
/// O voto que desempata é o de qualidade: o de quem primeiro votou exercendo a presidência. Sem ele, é o do lugar da presidência
/// ou, se ninguém votou por esse lugar, o do vice que a substitui, ainda que ele tenha votado antes de assumir.
/// </para>
/// </summary>
internal static class ContagemDosVotos
{
    /// <summary>Se a regra declara uma votação que se sabe contar: com critério, quórum e número de integrantes definidos.</summary>
    internal static bool Atende(RegraDeDeliberacao regra)
    {
        ArgumentNullException.ThrowIfNull(regra);
        return regra is { AtoIndividualSemVotacao: false, Integrantes: not null, Quorum: not null, Criterio: not null };
    }

    /// <param name="regra">A regra de deliberação publicada com a banca.</param>
    /// <param name="votosVigentes">Os votos que contam, um por lugar.</param>
    /// <param name="designacaoDeQuemExerceAPresidenciaId">O lugar por onde vota quem exerce a presidência; nulo quando ninguém a exerce.</param>
    internal static ResultadoDaContagem Apurar(
        RegraDeDeliberacao regra,
        IReadOnlyCollection<VotoDoTitular> votosVigentes,
        Guid? designacaoDeQuemExerceAPresidenciaId)
    {
        ArgumentNullException.ThrowIfNull(regra);
        ArgumentNullException.ThrowIfNull(votosVigentes);
        ArgumentOutOfRangeException.ThrowIfEqual(designacaoDeQuemExerceAPresidenciaId, Guid.Empty);
        if (!Atende(regra)) { throw new ArgumentException("A contagem não atende à regra de deliberação da banca.", nameof(regra)); }
        ConferirVotos(regra, votosVigentes);

        int quorum = regra.Quorum!.Value;
        return votosVigentes.Count < quorum
            ? new FaltamVotos(quorum - votosVigentes.Count)
            : ApurarComQuorum(regra, votosVigentes, designacaoDeQuemExerceAPresidenciaId);
    }

    private static ResultadoDaContagem ApurarComQuorum(
        RegraDeDeliberacao regra, IReadOnlyCollection<VotoDoTitular> votos, Guid? exercenteId) =>
        regra.Criterio == CriterioDeVotacao.Unanimidade
            ? PorUnanimidade(regra, votos)
            : PorMaioria(regra, votos, exercenteId);

    // A unanimidade é a dos votos registrados, e não a de todos os integrantes da banca.
    private static ResultadoDaContagem PorUnanimidade(RegraDeDeliberacao regra, IReadOnlyCollection<VotoDoTitular> votos) =>
        votos.Select(static voto => voto.Sentido).Distinct().ToList() is [var unico]
            ? new SentidoApurado(unico)
            : SemUnanimidade(regra.SemUnanimidade);

    private static ResultadoDaContagem SemUnanimidade(ResultadoSemUnanimidade? declarado) => declarado switch
    {
        ResultadoSemUnanimidade.Favoravel => PelaRegraDoEdital(SentidoDoMotivo.Favoravel),
        ResultadoSemUnanimidade.Desfavoravel => PelaRegraDoEdital(SentidoDoMotivo.Desfavoravel),
        ResultadoSemUnanimidade.NovaVotacao => new ExigeNovaVotacao(),
        _ => throw new UnreachableException("A banca de unanimidade não declara o resultado para quando ela não é alcançada."),
    };

    private static SentidoApurado PelaRegraDoEdital(SentidoDoMotivo sentido) => new(sentido) { PelaRegraSemUnanimidade = true };

    private static ResultadoDaContagem PorMaioria(
        RegraDeDeliberacao regra, IReadOnlyCollection<VotoDoTitular> votos, Guid? exercenteId)
    {
        VotoDoTitular? desempate = VotoDeDesempate(votos, exercenteId);
        if (regra.Desempate == DesempateDaVotacao.VotoDaPresidencia && desempate is null && AdmiteFicarSemMaioria(regra, votos.Count))
        {
            return new FaltaVotoDaPresidencia();
        }

        return SentidoComMaioria(regra, votos) is { } sentido ? new SentidoApurado(sentido) : SemMaioria(regra, desempate);
    }

    // Na absoluta, até o dobro da metade dos integrantes; na simples, a quantidade par.
    private static bool AdmiteFicarSemMaioria(RegraDeDeliberacao regra, int quantidade) =>
        regra.Criterio == CriterioDeVotacao.MaioriaAbsoluta
            ? quantidade <= 2 * (regra.Integrantes!.Value / 2)
            : quantidade % 2 == 0;

    // Sem maioria, o desempate pela presidência já tem o voto: sem ele a contagem não chega até aqui.
    private static ResultadoDaContagem SemMaioria(RegraDeDeliberacao regra, VotoDoTitular? desempate) =>
        regra.Desempate == DesempateDaVotacao.NovaVotacao
            ? new ExigeNovaVotacao()
            : new SentidoApurado(desempate!.Sentido) { PorDesempate = true };

    private static void ConferirVotos(RegraDeDeliberacao regra, IReadOnlyCollection<VotoDoTitular> votos)
    {
        ConferirUmVotoPorTitular(regra.Integrantes!.Value, votos);
        ConferirVotoDaPresidencia(votos);
        if (votos.Any(static voto => !Enum.IsDefined(voto.Sentido) || !Enum.IsDefined(voto.Funcao)))
        {
            throw new ArgumentException("Há voto sem sentido ou função válidos.", nameof(votos));
        }
    }

    private static void ConferirUmVotoPorTitular(int integrantes, IReadOnlyCollection<VotoDoTitular> votos)
    {
        if (votos.DistinctBy(static voto => voto.DesignacaoDoTitularId).Count() != votos.Count || votos.Count > integrantes)
        {
            throw new ArgumentException("Cada titular da banca tem um único voto.", nameof(votos));
        }

        if (votos.Any(static voto => voto.DesignacaoDoTitularId == Guid.Empty))
        {
            throw new ArgumentException("Há voto sem a designação do titular.", nameof(votos));
        }
    }

    private static void ConferirVotoDaPresidencia(IReadOnlyCollection<VotoDoTitular> votos)
    {
        if (votos.Count(EDaPresidencia) > 1)
        {
            throw new ArgumentException("A banca tem uma única presidência, que é um dos titulares.", nameof(votos));
        }
    }

    private static SentidoDoMotivo? SentidoComMaioria(RegraDeDeliberacao regra, IReadOnlyCollection<VotoDoTitular> votos)
    {
        int favoraveis = votos.Count(static voto => voto.Sentido == SentidoDoMotivo.Favoravel);
        int desfavoraveis = votos.Count - favoraveis;

        return regra.Criterio == CriterioDeVotacao.MaioriaAbsoluta
            ? PorMaioriaAbsoluta(favoraveis, desfavoraveis, regra.Integrantes!.Value)
            : PorMaioriaSimples(favoraveis, desfavoraveis);
    }

    private static SentidoDoMotivo? PorMaioriaSimples(int favoraveis, int desfavoraveis)
    {
        if (favoraveis == desfavoraveis)
        {
            return null;
        }

        return favoraveis > desfavoraveis ? SentidoDoMotivo.Favoravel : SentidoDoMotivo.Desfavoravel;
    }

    // Mais da metade dos integrantes da banca, e não só de quem votou.
    private static SentidoDoMotivo? PorMaioriaAbsoluta(int favoraveis, int desfavoraveis, int integrantes)
    {
        int metade = integrantes / 2;
        if (favoraveis > metade)
        {
            return SentidoDoMotivo.Favoravel;
        }

        return desfavoraveis > metade ? SentidoDoMotivo.Desfavoravel : null;
    }

    private static VotoDoTitular? VotoDeDesempate(IReadOnlyCollection<VotoDoTitular> votos, Guid? exercenteId) =>
        votos.SingleOrDefault(static voto => voto.DeQualidade)
        ?? votos.SingleOrDefault(EDaPresidencia)
        ?? votos.SingleOrDefault(voto => voto.Funcao == FuncaoNaBanca.VicePresidencia && voto.DesignacaoDoTitularId == exercenteId);

    private static bool EDaPresidencia(VotoDoTitular voto) => voto.Funcao == FuncaoNaBanca.Presidencia;
}
