namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AvaliacoesVigentesDaEtapaTestsCenarios
{
    private readonly IAvaliacoesDaEtapaReader _avaliacoes = Substitute.For<IAvaliacoesDaEtapaReader>();
    private readonly ILeitorDosConflitosDoRetornoDoInep _conflitos = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
    private readonly Guid _etapa = Guid.NewGuid();
    private readonly Guid _processo = Guid.NewGuid();

    [Fact]
    public async Task ListarAsync_RecursoEImportacao_RetornaSomenteRecurso()
    {
        AvaliacaoVigente importada = Avaliacao(Guid.NewGuid(), Guid.NewGuid(), "2024");
        AvaliacaoVigente recurso = importada with { VeioDeRecurso = true };
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([importada, recurso], []));
        AvaliacoesVigentesLidas resultado = await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos)
            .ListarAsync(Configuracao(400), _processo, _etapa, [recurso.InscricaoId]);
        resultado.Avaliacoes.Should().ContainSingle().Which.Should().BeSameAs(recurso);
    }

    [Fact]
    public async Task ListarAsync_RecursoEConflito_RetornaSomenteRecurso()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 2);
        AvaliacaoVigente recurso = Avaliacao(conflito.Inscricao.Id, conflito.CursosAtuais[0], "2024") with { VeioDeRecurso = true };
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([recurso], [new(conflito.Inscricao.Id, recurso.Edicao)]));
        _conflitos.ListarAsync(_processo, _etapa, "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
        AvaliacoesVigentesLidas resultado = await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos)
            .ListarAsync(Configuracao(400), _processo, _etapa, [recurso.InscricaoId]);
        resultado.Avaliacoes.Should().ContainSingle().Which.Should().BeSameAs(recurso);
    }

    [Fact(DisplayName = "O conflito sem decisão permanece nos dois cursos com notas corrigidas")]
    public async Task ListarAsync_DoisCursosCorrigidosComConflito_MantemAsPendencias()
    {
        Guid cursoA = Guid.NewGuid(), cursoB = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = ConflitoComDecisaoEmCadaCurso(cursoA, cursoB) with { Decisoes = [] };
        AvaliacaoVigente[] recursos = [Avaliacao(conflito.Inscricao.Id, cursoA, "2024") with { VeioDeRecurso = true },
            Avaliacao(conflito.Inscricao.Id, cursoB, "2024") with { VeioDeRecurso = true }];
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas(recursos, [new(conflito.Inscricao.Id, recursos[0].Edicao)]));
        _conflitos.ListarAsync(_processo, _etapa, "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
        AvaliacoesVigentesLidas resultado = await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos)
            .ListarAsync(Configuracao(0), _processo, _etapa, [conflito.Inscricao.Id]);
        resultado.Avaliacoes.Should().BeEquivalentTo(recursos);
        resultado.CursosAguardandoDecisao.Select(static curso => curso.OfertaCursoOrigemId).Should().BeEquivalentTo(new[] { cursoA, cursoB });
    }

    [Fact(DisplayName = "O conflito permanece no curso em conflito e no curso com nota corrigida")]
    public async Task ListarAsync_CursoEmConflitoEOutroCorrigido_MantemAsDuasPendencias()
    {
        Guid cursoA = Guid.NewGuid(), cursoB = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = ConflitoComDecisaoEmCadaCurso(cursoA, cursoB) with { Decisoes = [] };
        AvaliacaoVigente recurso = Avaliacao(conflito.Inscricao.Id, cursoB, "2024") with { VeioDeRecurso = true };
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([recurso], [new(conflito.Inscricao.Id, recurso.Edicao)]));
        _conflitos.ListarAsync(_processo, _etapa, "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
        AvaliacoesVigentesLidas resultado = await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos)
            .ListarAsync(Configuracao(0), _processo, _etapa, [conflito.Inscricao.Id]);
        resultado.Avaliacoes.Single(a => a.OfertaCursoId == cursoA).Situacao.Should().Be(SituacaoDaAvaliacao.EmConflito);
        resultado.CursosAguardandoDecisao.Select(static curso => curso.OfertaCursoOrigemId).Should().BeEquivalentTo(new[] { cursoA, cursoB });
    }

    [Fact(DisplayName = "O conflito decidido não é apontado como pendente")]
    public async Task ListarAsync_ConflitoDecidido_NaoApontaPendencia()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 2);
        AvaliacoesVigentesLidas resultado = await ListarAsync(conflito, Configuracao(400));
        resultado.CursosAguardandoDecisao.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_RecursoSemImportacao_RetornaRecurso()
    {
        AvaliacaoVigente recurso = Avaliacao(Guid.NewGuid(), Guid.NewGuid(), "2024") with { VeioDeRecurso = true };
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([recurso], []));
        AvaliacoesVigentesLidas resultado = await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos)
            .ListarAsync(Configuracao(400), _processo, _etapa, [recurso.InscricaoId]);
        resultado.Avaliacoes.Should().ContainSingle().Which.Should().BeSameAs(recurso);
    }

    [Theory]
    [InlineData(1, SituacaoDaAvaliacao.EmConflito)]
    [InlineData(2, SituacaoDaAvaliacao.Apurada)]
    public async Task ListarAsync_DecisaoEliminadaOuConcorrente_RetornaSituacaoAtual(int numero, SituacaoDaAvaliacao esperada)
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, numero);
        AvaliacaoVigente resultado = (await ListarAsync(conflito, Configuracao(400))).Avaliacoes.Single();
        resultado.Situacao.Should().Be(esperada);
        if (numero == 1) { resultado.Media.Should().BeNull(); resultado.Areas.Should().BeEmpty(); }
        else { resultado.Media.Should().NotBeNull(); resultado.Areas.Single().Nota.Should().Be(500); }
    }

    [Theory(DisplayName = "Com todas as linhas eliminadas, a avaliação sai apurada com as notas da linha escolhida ou, sem escolha, da indicada")]
    [InlineData(0, 200)]
    [InlineData(1, 100)]
    public async Task ListarAsync_TodasEliminadasComOuSemDecisao_SaiApurada(int decisao, int nota)
    {
        AvaliacoesVigentesLidas resultado = await ListarAsync(CriarConflito(100, 200, decisao), Configuracao(400));
        resultado.CursosSemLinhaConcorrente.Should().ContainSingle();
        AvaliacaoVigente avaliacao = resultado.Avaliacoes.Should().ContainSingle().Which;
        avaliacao.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        avaliacao.Media!.Valor.Should().Be(nota);
        avaliacao.Areas.Single().Nota.Should().Be(nota);
    }

    [Fact]
    public async Task ListarAsync_TodasEliminadasEEmpatadas_SoInformaOCurso()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 100, 0);
        AvaliacoesVigentesLidas resultado = await ListarAsync(conflito, Configuracao(400));
        resultado.Avaliacoes.Should().BeEmpty();
        resultado.CursosSemLinhaConcorrente.Should().Equal(new PendenciaNoCurso(conflito.Inscricao.Id, conflito.CursosAtuais[0], EdicaoDoEnemDaNota.De("2024")));
    }

    [Fact]
    public async Task ListarAsync_TodasEliminadasNumCursoESemDecisaoNoOutro_SeparaOsCursos()
    {
        Guid cursoA = Guid.NewGuid(), cursoB = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = ConflitoComDecisaoEmCadaCurso(cursoA, cursoB);
        conflito = conflito with { Linhas = [conflito.Linhas[0], conflito.Linhas[0] with { NumeroDaLinha = 2 }], Decisoes = [] };
        ConfiguracaoPublicada edital = ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(_etapa, 5));
        AvaliacoesVigentesLidas resultado = await ListarAsync(conflito, edital);
        resultado.CursosSemLinhaConcorrente.Select(static curso => curso.OfertaCursoOrigemId).Should().Equal(cursoA);
        AvaliacaoVigente avaliacao = resultado.Avaliacoes.Should().ContainSingle().Which;
        avaliacao.OfertaCursoId.Should().Be(cursoB);
        avaliacao.Situacao.Should().Be(SituacaoDaAvaliacao.EmConflito);
    }

    [Fact]
    public async Task ListarAsync_Retificacao_ReavaliaMesmaDecisao()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 1);
        AvaliacaoVigente antes = (await ListarAsync(conflito, Configuracao(50))).Avaliacoes.Single();
        AvaliacaoVigente depois = (await ListarAsync(conflito, Configuracao(400))).Avaliacoes.Single();
        antes.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        depois.Situacao.Should().Be(SituacaoDaAvaliacao.EmConflito);
        depois.Media.Should().BeNull();
        depois.Areas.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_CursoNovoSemAvaliacao_CompletaEConsideraDecisaoPorCurso()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        IReadOnlyList<AvaliacaoVigente> resultado = (await ListarAsync(conflito, edital)).Avaliacoes;
        resultado.Should().HaveCount(2);
        resultado.Single(a => a.OfertaCursoId == curso).Situacao.Should().Be(SituacaoDaAvaliacao.EmConflito);
        resultado.Single(a => a.OfertaCursoId != curso).Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
    }

    [Fact]
    public async Task ListarAsync_CursoForaDosAtuais_EIgnorado()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 2);
        conflito = conflito with { CursosAtuais = [] };
        (await ListarAsync(conflito, Configuracao(400))).Avaliacoes.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_SemLinhas_NaoRetornaAvaliacao()
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 0) with { Linhas = [] };
        (await ListarAsync(conflito, Configuracao(400))).Avaliacoes.Should().BeEmpty();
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
        IReadOnlyList<AvaliacaoVigente> resultado = (await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos).ListarAsync(Configuracao(400), _processo, _etapa, [id])).Avaliacoes;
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
        IReadOnlyList<AvaliacaoVigente> resultado = (await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos).ListarAsync(Configuracao(400), _processo, _etapa, [])).Avaliacoes;
        resultado.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_VariosCursos_ResolveConcorrenciaEmCadaCurso()
    {
        Guid cursoA = Guid.NewGuid(), cursoB = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = ConflitoComDecisaoEmCadaCurso(cursoA, cursoB);
        ConfiguracaoPublicada edital = ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(_etapa, 5));
        IReadOnlyList<AvaliacaoVigente> resultado = (await ListarAsync(conflito, edital)).Avaliacoes;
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
        IReadOnlyList<AvaliacaoVigente> resultado = (await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos).ListarAsync(Configuracao(400), _processo, _etapa, [])).Avaliacoes;
        resultado.Should().Equal(esperadas);
    }

    private static AvaliacaoVigente Avaliacao(Guid inscricao, Guid oferta, string codigo) =>
        new(inscricao, oferta, "A", EdicaoDoEnemDaNota.De(codigo), SituacaoDaAvaliacao.Apurada, null, []);

    private async Task<AvaliacoesVigentesLidas> ListarAsync(ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada configuracao)
    {
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([], [new(conflito.Inscricao.Id, EdicaoDoEnemDaNota.De("2024"))]));
        _conflitos.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
        return await new AvaliacoesVigentesDaEtapa(_avaliacoes, _conflitos).ListarAsync(configuracao, _processo, _etapa, [conflito.Inscricao.Id]);
    }

    private static ConfiguracaoPublicada Configuracao(decimal corte) =>
        ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", corte));

    private static ConflitoDoRetornoDoInep CriarConflito(decimal primeira, decimal segunda, int decisao)
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito[] linhas = [Linha(curso, 1, primeira), Linha(curso, 2, segunda)];
        DecisaoVigenteDoConflito[] decisoes = decisao == 0 ? [] : [new(Guid.NewGuid(), curso, linhas[decisao - 1].Id, decisao, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]))];
        return new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [curso], linhas, decisoes);
    }

    // A linha decidida no curso A não atinge o corte; a do curso B atinge.
    private static ConflitoDoRetornoDoInep ConflitoComDecisaoEmCadaCurso(Guid cursoA, Guid cursoB)
    {
        ConflitoDoRetornoDoInep conflito = CriarConflito(100, 500, 0);
        LinhaDoConflito primeira = conflito.Linhas[0] with { Avaliacoes = [new(cursoA, "A", 4, 1), new(cursoB, "B", 8, 1)] };
        LinhaDoConflito segunda = conflito.Linhas[1] with { Avaliacoes = [new(cursoA, "A", 8, 1), new(cursoB, "B", 8, 1)] };
        return conflito with
        {
            CursosAtuais = [cursoA, cursoB],
            Linhas = [primeira, segunda],
            Decisoes = [new(Guid.NewGuid(), cursoA, primeira.Id, 1, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1])),
                new(Guid.NewGuid(), cursoB, segunda.Id, 2, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]))]
        };
    }

    private static LinhaDoConflito Linha(Guid curso, int numero, decimal nota) =>
        new(Guid.NewGuid(), numero, numero.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [new("REDACAO", nota, SituacaoDaProvaNoEnem.Presente)], [new(curso, "A", nota, 1)]);
}
