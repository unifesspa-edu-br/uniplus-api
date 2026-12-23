namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Conta os votos de um julgamento pela regra de deliberação publicada com a banca (UNI-REQ-0275). Vale para as bancas com
/// votação, por maioria simples ou absoluta, e só para as regras que <see cref="Atende"/> aceita. Sem maioria, a regra desempata
/// pelo voto da presidência ou manda votar de novo.
/// <para>
/// O voto que desempata é o de qualidade: o de quem primeiro votou exercendo a presidência. Sem ele, é o do lugar da presidência
/// ou, se ninguém votou por esse lugar, o do vice que a substitui, ainda que ele tenha votado antes de assumir.
/// </para>
/// </summary>
internal static class ContagemDosVotos
{
    /// <summary>Se a regra declara uma votação que se sabe contar: por maioria, com quórum e número de integrantes definidos.</summary>
    internal static bool Atende(RegraDeDeliberacao regra)
    {
        ArgumentNullException.ThrowIfNull(regra);
        return regra is { AtoIndividualSemVotacao: false, Integrantes: not null, Quorum: not null }
            && regra.Criterio is CriterioDeVotacao.MaioriaSimples or CriterioDeVotacao.MaioriaAbsoluta;
    }

    /// <param name="regra">A regra de deliberação publicada com a banca.</param>
    /// <param name="votosVigentes">Os votos que contam, um por lugar.</param>
    /// <param name="designacaoDeQuemExerceAPresidenciaId">O lugar por onde vota quem exerce a presidência; nulo quando ninguém a exerce.</param>
    /// <param name="votosEsperados">Quantos votos a votação espera, como diz <see cref="AtuacaoNoJulgamento.VotosEsperados"/>.</param>
    internal static ResultadoDaContagem Apurar(
        RegraDeDeliberacao regra,
        IReadOnlyCollection<VotoDoTitular> votosVigentes,
        Guid? designacaoDeQuemExerceAPresidenciaId,
        int votosEsperados)
    {
        ArgumentNullException.ThrowIfNull(regra);
        ArgumentNullException.ThrowIfNull(votosVigentes);
        ArgumentOutOfRangeException.ThrowIfEqual(designacaoDeQuemExerceAPresidenciaId, Guid.Empty);
        if (!Atende(regra)) { throw new ArgumentException("A contagem não atende à regra de deliberação da banca.", nameof(regra)); }
        ConferirVotos(regra, votosVigentes);

        return votosVigentes.Count < votosEsperados
            ? new FaltamVotos(votosEsperados - votosVigentes.Count)
            : ApurarComQuorum(regra, votosVigentes, designacaoDeQuemExerceAPresidenciaId);
    }

    private static ResultadoDaContagem ApurarComQuorum(
        RegraDeDeliberacao regra, IReadOnlyCollection<VotoDoTitular> votos, Guid? exercenteId) =>
        SentidoComMaioria(regra, votos) is { } sentido
            ? new SentidoApurado(sentido)
            : SemMaioria(regra, votos, exercenteId);

    private static ResultadoDaContagem SemMaioria(
        RegraDeDeliberacao regra, IReadOnlyCollection<VotoDoTitular> votos, Guid? exercenteId) =>
        regra.Desempate == DesempateDaVotacao.NovaVotacao ? new ExigeNovaVotacao() : PeloVotoDeDesempate(votos, exercenteId);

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

    private static ResultadoDaContagem PeloVotoDeDesempate(IReadOnlyCollection<VotoDoTitular> votos, Guid? exercenteId)
    {
        VotoDoTitular? voto = votos.SingleOrDefault(static voto => voto.DeQualidade)
            ?? votos.SingleOrDefault(EDaPresidencia)
            ?? votos.SingleOrDefault(voto => voto.Funcao == FuncaoNaBanca.VicePresidencia && voto.DesignacaoDoTitularId == exercenteId);

        return voto is null ? new FaltaVotoDaPresidencia() : new SentidoApurado(voto.Sentido);
    }

    private static bool EDaPresidencia(VotoDoTitular voto) => voto.Funcao == FuncaoNaBanca.Presidencia;
}
