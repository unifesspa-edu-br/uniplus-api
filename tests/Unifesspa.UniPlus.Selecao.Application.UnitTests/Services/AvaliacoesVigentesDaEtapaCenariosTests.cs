namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AvaliacoesVigentesDaEtapaTestsCenarios
{
    private readonly IAvaliacoesDaEtapaReader _avaliacoes = Substitute.For<IAvaliacoesDaEtapaReader>();
    private readonly ILeitorDosConflitosDoRetornoDoInep _conflitos = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
    private readonly Guid _etapa = Guid.NewGuid();
    private readonly Guid _processo = Guid.NewGuid();

    [Theory]
    [InlineData(1, SituacaoDaAvaliacao.EmConflito)]
    [InlineData(2, SituacaoDaAvaliacao.Apurada)]
    public async Task ListarAsync_DecisaoEliminadaOuConcorrente_RetornaSituacaoAtual(int numero, SituacaoDaAvaliacao esperada)
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, numero);
        AvaliacaoVigente resultado = (await ListarAsync(conflito, Configuracao(400))).Single();
        resultado.Situacao.Should().Be(esperada);
        if (numero == 1) { resultado.Media.Should().BeNull(); resultado.Areas.Should().BeEmpty(); }
        else { resultado.Media.Should().NotBeNull(); resultado.Areas.Single().Nota.Should().Be(500); }
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(0, 200)]
    public async Task ListarAsync_TodasEliminadas_UsaDecisaoOuIndicacao(int decisao, int nota)
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 200, decisao);
        ConfiguracaoPublicada configuracao = Configuracao(400);
        AvaliacaoVigente resultado = (await ListarAsync(conflito, configuracao)).Single();
        resultado.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        resultado.Areas.Single().Nota.Should().Be(nota);
        VerificarEliminacao(resultado, configuracao);
    }

    [Theory]
    [InlineData(100, 100)]
    [InlineData(100, 200)]
    public async Task ListarAsync_TodasEliminadasComEmpate_OrdemNaoAlteraNotas(int primeira, int segunda)
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(primeira, segunda, 0, true);
        ConfiguracaoPublicada configuracao = Configuracao(400);
        AvaliacaoVigente direta = (await ListarAsync(conflito, configuracao)).Single();
        AvaliacaoVigente inversa = (await ListarAsync(conflito with { Linhas = conflito.Linhas.Reverse().ToArray() }, configuracao)).Single();
        direta.Areas.Should().Equal(inversa.Areas);
        VerificarEliminacao(direta, configuracao);
        VerificarEliminacao(inversa, configuracao);
        Causas(direta, configuracao).Should().Equal(Causas(inversa, configuracao));
    }

    [Theory]
    [InlineData(1, 100, 200)]
    [InlineData(0, 100, 200)]
    [InlineData(0, 100, 100)]
    public async Task ListarAsync_TodasEliminadasPorNota_CausaIgualNasDuasOrdens(int decisao, int primeira, int segunda)
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(primeira, segunda, decisao);
        ConfiguracaoPublicada configuracao = ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(_etapa, 400));
        AvaliacaoVigente direta = (await ListarAsync(conflito, configuracao)).Single();
        AvaliacaoVigente inversa = (await ListarAsync(conflito with { Linhas = conflito.Linhas.Reverse().ToArray() }, configuracao)).Single();
        direta.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        inversa.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        VerificarEliminacao(direta, configuracao);
        Causas(direta, configuracao).Should().Equal(Causas(inversa, configuracao));
    }

    [Fact]
    public async Task ListarAsync_Retificacao_ReavaliaMesmaDecisao()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 1);
        AvaliacaoVigente antes = (await ListarAsync(conflito, Configuracao(50))).Single();
        AvaliacaoVigente depois = (await ListarAsync(conflito, Configuracao(400))).Single();
        antes.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        depois.Situacao.Should().Be(SituacaoDaAvaliacao.EmConflito);
        depois.Media.Should().BeNull();
        depois.Areas.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_CursoNovoSemAvaliacao_CompletaEConsideraDecisaoPorCurso()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        IReadOnlyList<AvaliacaoVigente> resultado = await ListarAsync(conflito, edital);
        resultado.Should().HaveCount(2);
        resultado.Single(a => a.OfertaCursoId == curso).Situacao.Should().Be(SituacaoDaAvaliacao.EmConflito);
        resultado.Single(a => a.OfertaCursoId != curso).Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
    }

    [Fact]
    public async Task ListarAsync_CursoForaDosAtuais_EIgnorado()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 2);
        conflito = conflito with { CursosAtuais = [] };
        (await ListarAsync(conflito, Configuracao(400))).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_SemLinhas_NaoRetornaAvaliacao()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 0) with { Linhas = [] };
        (await ListarAsync(conflito, Configuracao(400))).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_DuasEdicoes_LeUmaVezCadaEOrdenaPreservandoApuradas()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 2);
        Guid id = conflito.Inscricao.Id;
        AvaliacaoVigente apurada = new(id, Guid.Empty, "A", EdicaoDoEnemDaNota.De("2023"), SituacaoDaAvaliacao.Apurada, null, []);
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([apurada], [new(id, EdicaoDoEnemDaNota.De("2025")), new(id, EdicaoDoEnemDaNota.De("2024"))]));
        _conflitos.ListarAsync(_processo, _etapa, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([conflito]);
        IReadOnlyList<AvaliacaoVigente> resultado = await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos).ListarAsync(Configuracao(400), _processo, _etapa, [id]);
        resultado.Select(a => a.Edicao.Ano).Should().Equal(2023, 2024, 2025);
        resultado[0].Should().BeSameAs(apurada);
        await _conflitos.Received(1).ListarAsync(_processo, _etapa, "2024", Arg.Any<CancellationToken>());
        await _conflitos.Received(1).ListarAsync(_processo, _etapa, "2025", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListarAsync_ConflitoAusenteNasChaves_NaoRetornaAvaliacao()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 2);
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([], [new(Guid.NewGuid(), EdicaoDoEnemDaNota.De("2024"))]));
        _conflitos.ListarAsync(_processo, _etapa, "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
        IReadOnlyList<AvaliacaoVigente> resultado = await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos).ListarAsync(Configuracao(400), _processo, _etapa, []);
        resultado.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_VariosCursos_ResolveConcorrenciaEmCadaCurso()
    {
        Guid cursoA = Guid.NewGuid(), cursoB = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 0);
        LinhaDoConflito primeira = conflito.Linhas[0] with { Avaliacoes = [new(cursoA, "A", 4, 1), new(cursoB, "B", 8, 1)] };
        LinhaDoConflito segunda = conflito.Linhas[1] with { Avaliacoes = [new(cursoA, "A", 8, 1), new(cursoB, "B", 8, 1)] };
        conflito = conflito with
        {
            CursosAtuais = [cursoA, cursoB],
            Linhas = [primeira, segunda],
            Decisoes = [new(Guid.NewGuid(), cursoA, primeira.Id, 1, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1])),
                new(Guid.NewGuid(), cursoB, segunda.Id, 2, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]))]
        };
        ConfiguracaoPublicada edital = ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(_etapa, 5));
        IReadOnlyList<AvaliacaoVigente> resultado = await ListarAsync(conflito, edital);
        resultado.Single(a => a.OfertaCursoId == cursoA).Situacao.Should().Be(SituacaoDaAvaliacao.EmConflito);
        AvaliacaoVigente cursoResolvido = resultado.Single(a => a.OfertaCursoId == cursoB);
        cursoResolvido.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        cursoResolvido.Areas.Single().Nota.Should().Be(500);
    }

    [Fact]
    public async Task ListarAsync_Ordenacao_ConsideraInscricaoOfertaAnoECodigoOrdinal()
    {
        Guid i1 = Guid.Parse("00000000-0000-0000-0000-000000000001"), i2 = Guid.Parse("00000000-0000-0000-0000-000000000002");
        Guid o1 = Guid.Parse("00000000-0000-0000-0000-000000000001"), o2 = Guid.Parse("00000000-0000-0000-0000-000000000002");
        AvaliacaoVigente[] esperadas = [Avaliacao(i1, o1, "02024"), Avaliacao(i1, o1, "2024"), Avaliacao(i1, o1, "2025"),
            Avaliacao(i1, o2, "2023"), Avaliacao(i2, o1, "2023")];
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas(esperadas.Reverse().ToArray(), []));
        IReadOnlyList<AvaliacaoVigente> resultado = await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos).ListarAsync(Configuracao(400), _processo, _etapa, []);
        resultado.Should().Equal(esperadas);
    }

    private static AvaliacaoVigente Avaliacao(Guid inscricao, Guid oferta, string codigo) =>
        new(inscricao, oferta, "A", EdicaoDoEnemDaNota.De(codigo), SituacaoDaAvaliacao.Apurada, null, []);

    private void VerificarEliminacao(AvaliacaoVigente resultado, ConfiguracaoPublicada configuracao) =>
        Causas(resultado, configuracao).Should().ContainSingle().Which.Regra.Should().Be(configuracao.Avaliacao.Classificacao!.RegrasEliminacao.First().Regra);

    private IReadOnlyList<EliminacaoAtingida> Causas(AvaliacaoVigente resultado, ConfiguracaoPublicada configuracao)
    {
        PrecisaoDaNotaDoEdital precisao = PrecisaoDaNotaDoEdital.DaOuMaisPrecisa(configuracao.Avaliacao.Classificacao);
        var entrada = new AvaliacaoParaEliminacao(resultado.Areas, EvidenciaDoRetornoDoInep.ComResultado(resultado.Edicao.Ano),
            [new ResultadoNaEtapa(_etapa, precisao.Cortar(resultado.Media!), false)]);
        return ApuracaoDasEliminacoes.Apurar(configuracao.Avaliacao.Classificacao!.RegrasEliminacao.ToList(), entrada);
    }

    private async Task<IReadOnlyList<AvaliacaoVigente>> ListarAsync(ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada configuracao)
    {
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([], [new(conflito.Inscricao.Id, EdicaoDoEnemDaNota.De("2024"))]));
        _conflitos.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
        return await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos).ListarAsync(configuracao, _processo, _etapa, [conflito.Inscricao.Id]);
    }

    private static ConfiguracaoPublicada Configuracao(decimal corte) =>
        ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", corte));

    private static ConflitoDoRetornoDoInep CriarConflito(decimal primeira, decimal segunda, int decisao, bool empate = false)
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito[] linhas = [Linha(curso, 1, primeira, empate ? 8 : primeira), Linha(curso, 2, segunda, empate ? 8 : segunda)];
        DecisaoVigenteDoConflito[] decisoes = decisao == 0 ? [] : [new(Guid.NewGuid(), curso, linhas[decisao - 1].Id, decisao, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]))];
        return new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [curso], linhas, decisoes);
    }

    private static LinhaDoConflito Linha(Guid curso, int numero, decimal nota, decimal media) =>
        new(Guid.NewGuid(), numero, numero.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [new("REDACAO", nota, SituacaoDaProvaNoEnem.Presente)], [new(curso, "A", media, 1)]);
}
