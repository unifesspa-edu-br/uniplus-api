namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.OfertasComCotaDeTeste;

/// <summary>
/// As inscrições cujos cursos têm as mesmas modalidades são resolvidas com um contexto só, e o resultado de cada uma é o mesmo
/// que ela teria resolvida sozinha, com as próprias opções de curso.
/// </summary>
public sealed class ResolucaoPelasModalidadesDosCursosTests
{
    private static readonly Guid Enfermagem = Guid.CreateVersion7();
    private static readonly Guid Medicina = Guid.CreateVersion7();
    private static readonly Guid Fisica = Guid.CreateVersion7();
    private static readonly Guid Quimica = Guid.CreateVersion7();
    private static readonly Guid Letras = Guid.CreateVersion7();
    private static readonly Guid Pedagogia = Guid.CreateVersion7();
    private static readonly Guid ForaDaVersao = Guid.CreateVersion7();
    private static readonly Guid?[] Escolhas = [null, Enfermagem, Medicina, Fisica, Quimica, Letras, Pedagogia, ForaDaVersao];

    private readonly CenarioDasInscricoesEmVariosCursos _cenario = new();

    [Fact(DisplayName = "Resolver juntas dá o mesmo que resolver uma por chamada, em toda combinação de 1ª e 2ª opção de curso")]
    public async Task TodasAsCombinacoes_JuntasIgualAUmaPorChamada()
    {
        Guid ilegivel = _cenario.PublicarSemLeitura();
        Guid comDuasOpcoes = _cenario.Publicar(2, Cursos());
        Guid comUmaOpcao = _cenario.Publicar(1, Cursos());
        InscricaoNaVersaoFixada[] inscricoes = [.. new[] { comDuasOpcoes, ilegivel, comUmaOpcao }.SelectMany(EmTodasAsCombinacoes)];

        Dictionary<Guid, string> juntas = await _cenario.ResolverJuntasAsync(inscricoes);

        juntas.Should().Equal(await _cenario.ResolverUmaPorChamadaAsync(inscricoes));
        Recusadas(juntas).Should().BeEquivalentTo(inscricoes.Where(i => i.VersaoFormularioId == ilegivel).Select(static i => i.Id));
        juntas.Values.Count(static r => r.Contains($"gravar {CenarioDasInscricoesEmVariosCursos.FaixaEtaria}", StringComparison.Ordinal))
            .Should().Be(inscricoes.Count(i => i.VersaoFormularioId != ilegivel));
        // Sem resultados diferentes entre os conjuntos de modalidades, a igualdade acima não provaria nada.
        ResultadosDiferentes(juntas, inscricoes, comDuasOpcoes).Should().Be(ResultadosDaHelena + ResultadosDoBruno);
    }

    [Fact(DisplayName = "A data de referência que não se lê recusa cada inscrição como a recusaria sozinha")]
    public async Task VersaoPosteriorIlegivel_RecusaTodasComoSozinhas()
    {
        InscricaoNaVersaoFixada[] inscricoes = [.. EmTodasAsCombinacoes(_cenario.Publicar(2, Cursos()))];
        _cenario.PublicarSemLeitura();

        Dictionary<Guid, string> juntas = await _cenario.ResolverJuntasAsync(inscricoes);

        juntas.Should().Equal(await _cenario.ResolverUmaPorChamadaAsync(inscricoes));
        Recusadas(juntas).Should().HaveCount(inscricoes.Length);
    }

    [Fact(DisplayName = "Cursos com as mesmas modalidades: o contexto é montado uma vez sem 2ª opção e uma vez com ela, para qualquer par de cursos")]
    public async Task CursosComAsMesmasModalidades_UmContextoPorConjunto()
    {
        Guid[] cursos = [.. Enumerable.Range(0, 10).Select(static _ => Guid.CreateVersion7())];
        Guid versao = _cenario.Publicar(2, [.. cursos.Select(static (curso, posicao) => Oferta(curso, posicao + 1, Ampla, CotaDaLei))]);
        InscricaoNaVersaoFixada[] inscricoes = [.. cursos.SelectMany(primeira => cursos.Select(segunda =>
            _cenario.Inscrever(versao, primeira, segunda, CenarioDasInscricoesEmVariosCursos.RespostasDaHelena)))];

        await _cenario.ResolverJuntasAsync(inscricoes);

        _cenario.ContextosMontados.Should().Be(2);
    }

    [Fact(DisplayName = "Cursos com modalidades diferentes: um contexto por combinação de modalidades, e outro para quem não tem 1ª opção na versão")]
    public async Task CursosComModalidadesDiferentes_UmContextoPorCombinacao()
    {
        InscricaoNaVersaoFixada[] inscricoes = [.. EmTodasAsCombinacoes(_cenario.Publicar(2, Cursos()))];

        await _cenario.ResolverJuntasAsync(inscricoes);

        _cenario.ContextosMontados.Should().Be(1 + (ConjuntosDeModalidades * (ConjuntosDeModalidades + 1)));
    }

    private const int ConjuntosDeModalidades = 3;

    // São menos que as 13 combinações porque o formulário soma as modalidades das duas opções: a 1ª opção que não acrescenta
    // nada à 2ª dá os mesmos dados que outra que também não acrescenta.
    private const int ResultadosDaHelena = 11;
    private const int ResultadosDoBruno = 10;

    // A Medicina fica depois das outras, na ordem inversa da Enfermagem, a que é igual.
    private static ConfiguracaoDistribuicaoVagas[] Cursos() =>
    [
        Oferta(Enfermagem, 10, Ampla, CotaDaLei),
        Oferta(Fisica, 5, Ampla, ReservaPcd, ReservaIndigena),
        Oferta(Quimica, 8, ReservaIndigena, Ampla, ReservaPcd),
        Oferta(Letras, 20, Ampla),
        Oferta(Pedagogia, 12, Ampla),
        Oferta(Medicina, 3, CotaDaLei, Ampla),
    ];

    private IEnumerable<InscricaoNaVersaoFixada> EmTodasAsCombinacoes(Guid versao) =>
        from primeira in Escolhas
        from segunda in Escolhas
        from respostas in new[] { CenarioDasInscricoesEmVariosCursos.RespostasDaHelena, CenarioDasInscricoesEmVariosCursos.RespostasDoBruno }
        select _cenario.Inscrever(versao, primeira, segunda, respostas);

    private static IEnumerable<Guid> Recusadas(Dictionary<Guid, string> resultados) =>
        resultados.Where(static r => r.Value.StartsWith("recusada", StringComparison.Ordinal)).Select(static r => r.Key);

    private static int ResultadosDiferentes(Dictionary<Guid, string> resultados, InscricaoNaVersaoFixada[] inscricoes, Guid versao) =>
        inscricoes.Where(i => i.VersaoFormularioId == versao).Select(i => resultados[i.Id]).Distinct(StringComparer.Ordinal).Count();
}
