namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.NotasDoEnem;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ListarEdicoesDoEnemQueryHandlerTests
{
    private readonly ILeitorDosConflitosDoRetornoDoInep _conflitos = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
    private readonly ILeitorDasEdicoesDoEnem _leitor = Substitute.For<ILeitorDasEdicoesDoEnem>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();

    public ListarEdicoesDoEnemQueryHandlerTests() => PermitirEmQualquerBanca();

    private void PermitirEmQualquerBanca() => _verificador
        .PodeAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
        .Returns(ResultadoDoAcesso.Permitido);

    private void PermitirSoNasBancas(params Guid[] bancas) => _verificador
        .PodeAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
        .Returns(chamada => bancas.Contains(chamada.Arg<ResourceContext?>()!.Banca!.BancaId)
            ? ResultadoDoAcesso.Permitido
            : ResultadoDoAcesso.Negado);

    private Task<Result<IReadOnlyList<EdicaoDoEnemDto>>> Consultar(CenarioDoEnemDeTeste cenario, Guid etapa, int dias = 0) =>
        ListarEdicoesDoEnemQueryHandler.Handle(new(cenario.ProcessoId, etapa),
            cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(dias)), _leitor, _conflitos, _verificador, CancellationToken.None);

    [Fact]
    public async Task Handle_ConflitoVigenteSemLinhas_ContaConflitoPendente()
    {
        CenarioDoEnemDeTeste cenario = new("2025");
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [], [], []);
        _conflitos.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2025", Arg.Any<CancellationToken>()).Returns([conflito]);
        _leitor.ResumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", 1, null, 0, 0)]);
        (await Consultar(cenario, cenario.EtapaDoEnem.Id)).Value!.Single().ConflitosPendentes.Should().Be(1);
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 1)]
    public async Task Handle_ConflitosPorCurso_ContaInscricoesPendentesUmaVez(bool outroCurso, bool repetido, int esperado)
    {
        CenarioDoEnemDeTeste cenario = new("2025");
        Guid etapa = cenario.EtapaDoEnem.Id, semNota = Guid.NewGuid(), curso = Guid.NewGuid();
        cenario.ConfigurarEliminacao(ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(
            new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapa, 5)).Avaliacao.Classificacao!);
        LinhaDoConflito linha = new(Guid.NewGuid(), 1, "1", [], [new(semNota, "A", 4, 1), new(curso, "B", 8, 1)]);
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, outroCurso ? [semNota, curso] : [semNota], [linha], []);
        _conflitos.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2025", Arg.Any<CancellationToken>())
            .Returns(repetido ? [conflito, conflito with { OcorrenciaId = Guid.NewGuid() }] : [conflito]);
        _leitor.ResumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", 1, null, 0, 0)]);
        (await Consultar(cenario, etapa)).Value!.Single().ConflitosPendentes.Should().Be(esperado);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public async Task Handle_EdicoesDeclaradas_ConsultaUmaVezEMantemOrdem(int dias)
    {
        CenarioDoEnemDeTeste cenario = new("2025", "2024");
        _leitor.ResumirAsync(cenario.ProcessoId, cenario.EtapaDoEnem.Id, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2024", 1, null, 0, 0), new ResumoDaEdicaoDoEnem("2025", 0, null, 0, 0)]);
        Result<IReadOnlyList<EdicaoDoEnemDto>> resultado = await Consultar(cenario, cenario.EtapaDoEnem.Id, dias);
        resultado.Value!.Select(e => e.Edicao).Should().Equal("2025", "2024");
        resultado.Value!.Select(e => e.Situacao).Should().Equal(SituacaoDaConsultaAoInepDto.NaoExigida, SituacaoDaConsultaAoInepDto.PorFazer);
        await _leitor.Received(1).ResumirAsync(cenario.ProcessoId, cenario.EtapaDoEnem.Id,
            Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "2025", "2024" })), Arg.Any<CancellationToken>());
        cenario.ProcessoVivoNaoFoiConsultado();
    }

    [Theory]
    [InlineData(0, 0, SituacaoDaConsultaAoInepDto.NaoExigida)]
    [InlineData(1, 0, SituacaoDaConsultaAoInepDto.RetornoAguardado)]
    [InlineData(1, 2, SituacaoDaConsultaAoInepDto.Concluida)]
    public async Task Handle_RetornosPorEdicao_CalculaSituacao(int inscricoes, int partes, SituacaoDaConsultaAoInepDto esperada)
    {
        CenarioDoEnemDeTeste cenario = new("2025");
        ResumoDoUltimoEnvio envio = new(Guid.NewGuid(), CenarioDoEnemDeTeste.DepoisDoEncerramento, 1, 2);
        _leitor.ResumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", inscricoes, envio, partes, 3)]);
        EdicaoDoEnemDto item = (await Consultar(cenario, cenario.EtapaDoEnem.Id)).Value!.Single();
        item.Situacao.Should().Be(esperada);
        item.UltimoEnvio!.GeradoDepoisDoEncerramento.Should().BeTrue();
        item.TotalDeOcorrencias.Should().Be(3);
        item.ConflitosPendentes.Should().Be(0);
    }

    [Theory]
    [InlineData(SituacaoDaConsultaAoInepDto.NaoExigida, "\"NAO_EXIGIDA\"")]
    [InlineData(SituacaoDaConsultaAoInepDto.PorFazer, "\"POR_FAZER\"")]
    [InlineData(SituacaoDaConsultaAoInepDto.RetornoAguardado, "\"RETORNO_AGUARDADO\"")]
    [InlineData(SituacaoDaConsultaAoInepDto.Concluida, "\"CONCLUIDA\"")]
    public void Serializar_Situacao_UsaCodigoDoContrato(SituacaoDaConsultaAoInepDto situacao, string codigo) =>
        System.Text.Json.JsonSerializer.Serialize(situacao).Should().Be(codigo);

    [Fact]
    public async Task Handle_InscricaoProrrogada_RetornaPorFazer()
    {
        CenarioDoEnemDeTeste cenario = new("2025");
        cenario.ProrrogarInscricoesAte(CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(1));
        _leitor.ResumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", 1, new(Guid.NewGuid(), CenarioDoEnemDeTeste.DepoisDoEncerramento, 1, 1), 1, 0)]);
        EdicaoDoEnemDto item = (await Consultar(cenario, cenario.EtapaDoEnem.Id)).Value!.Single();
        item.Situacao.Should().Be(SituacaoDaConsultaAoInepDto.PorFazer);
        item.UltimoEnvio!.GeradoDepoisDoEncerramento.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, SituacaoDaConsultaAoInepDto.NaoExigida)]
    [InlineData(1, SituacaoDaConsultaAoInepDto.PorFazer)]
    public async Task Handle_SemInscricaoPeloSistema_EncerramentoNulo(int total, SituacaoDaConsultaAoInepDto esperada)
    {
        CenarioDoEnemDeTeste cenario = new(true, "2025");
        _leitor.ResumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", total, null, 0, 0)]);
        EdicaoDoEnemDto item = (await Consultar(cenario, cenario.EtapaDoEnem.Id)).Value!.Single();
        item.EncerramentoDasInscricoes.Should().BeNull();
        item.Situacao.Should().Be(esperada);
    }

    [Theory]
    [InlineData(true, NotasDoEnemErrorCodes.EtapaNaoEncontrada)]
    [InlineData(false, NotasDoEnemErrorCodes.EtapaSemNotaDoEnem)]
    public async Task Handle_EtapaInvalida_RetornaErro(bool inexistente, string codigo)
    {
        CenarioDoEnemDeTeste cenario = new("2025");
        Result<IReadOnlyList<EdicaoDoEnemDto>> resultado = await Consultar(cenario,
            inexistente ? Guid.NewGuid() : cenario.EtapaSemEnem.Id);
        resultado.Error!.Code.Should().Be(codigo);
        await _leitor.DidNotReceiveWithAnyArgs().ResumirAsync(default, default, default!, default);
    }

    [Fact(DisplayName = "a permissão na banca da etapa permite consultar todas as edições")]
    public async Task Handle_PermissaoNaBancaDaEtapa_ConsultaTodasAsEdicoes()
    {
        CenarioDoEnemDeTeste cenario = new("2025", "2024");
        PermitirSoNasBancas(cenario.BancaDaEdicao("2024"));
        _leitor.ResumirAsync(cenario.ProcessoId, cenario.EtapaDoEnem.Id, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", 0, null, 0, 0), new ResumoDaEdicaoDoEnem("2024", 1, null, 0, 4)]);

        Result<IReadOnlyList<EdicaoDoEnemDto>> resultado = await Consultar(cenario, cenario.EtapaDoEnem.Id);

        resultado.Value!.Select(e => e.Edicao).Should().Equal("2025", "2024");
        resultado.Value![^1].TotalDeOcorrencias.Should().Be(4);
        await _leitor.Received(1).ResumirAsync(cenario.ProcessoId, cenario.EtapaDoEnem.Id,
            Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "2025", "2024" })), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "a pessoa sem permissão em nenhuma banca recebe lista vazia e nada é lido das edições")]
    public async Task Handle_SemPermissaoEmNenhumaBanca_ListaVaziaSemLeitura()
    {
        CenarioDoEnemDeTeste cenario = new("2025", "2024");
        PermitirSoNasBancas();

        Result<IReadOnlyList<EdicaoDoEnemDto>> resultado = await Consultar(cenario, cenario.EtapaDoEnem.Id);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeEmpty();
        await _leitor.DidNotReceiveWithAnyArgs().ResumirAsync(default, default, default!, default);
    }

    [Fact(DisplayName = "a mesma banca atende edições distintas")]
    public async Task Handle_EdicoesDistintas_UsamMesmaBanca()
    {
        CenarioDoEnemDeTeste cenario = new("2025", "2024");
        _leitor.ResumirAsync(cenario.ProcessoId, cenario.EtapaDoEnem.Id, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", 0, null, 0, 0), new ResumoDaEdicaoDoEnem("2024", 0, null, 0, 0)]);

        Result<IReadOnlyList<EdicaoDoEnemDto>> resultado = await Consultar(cenario, cenario.EtapaDoEnem.Id);

        resultado.Value!.Select(e => e.Edicao).Should().Equal("2025", "2024");
        await _leitor.Received(1).ResumirAsync(cenario.ProcessoId, cenario.EtapaDoEnem.Id,
            Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "2025", "2024" })), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "cada edição é decidida com a permissão de consultar os envios no recurso da banca dela")]
    public async Task Handle_DecideCadaEdicaoPelaPermissaoDeConsultarOsEnvios()
    {
        CenarioDoEnemDeTeste cenario = new("2025", "2024");
        _leitor.ResumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaEdicaoDoEnem("2025", 0, null, 0, 0), new ResumoDaEdicaoDoEnem("2024", 0, null, 0, 0)]);

        await Consultar(cenario, cenario.EtapaDoEnem.Id);

        await ConferirPerguntaNaBancaAsync(cenario, "2025");
    }

    private Task<ResultadoDoAcesso> ConferirPerguntaNaBancaAsync(CenarioDoEnemDeTeste cenario, string edicao)
    {
        string consultar = PermissaoSelecao.EnviosDoInepConsultar.Codigo;
        Guid banca = cenario.BancaDaEdicao(edicao);
        return _verificador.Received(2).PodeAsync(
            Arg.Is<PermissionRequirement>(r => r.Permissao == consultar),
            Arg.Is<ResourceContext?>(r => r!.Banca!.BancaId == banca && r.Banca.VersaoConfiguracaoId == cenario.VersaoId),
            Arg.Any<CancellationToken>());
    }
}
