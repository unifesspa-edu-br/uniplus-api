namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ConflitosDoInep;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DecidirConflitoDoRetornoDoInepCommandHandlerTests
{
    private readonly IComposicaoDaBancaRepository _composicoes = Substitute.For<IComposicaoDaBancaRepository>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private Guid _bancaDoAto;
    private Guid? _ofertaEscolhida;
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly ILeitorDosConflitosDoRetornoDoInep _leitor = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
    private readonly IDecisoesDoConflitoDoInepRepository _decisoes = Substitute.For<IDecisoesDoConflitoDoInepRepository>();
    private readonly ICifradorDeTextoSensivel _cifrador = Substitute.For<ICifradorDeTextoSensivel>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public DecidirConflitoDoRetornoDoInepCommandHandlerTests()
    {
        _verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(c => DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Permitido, c.Arg<PermissionRequirement>(), c.Arg<ResourceContext?>()));
    }

    [Fact]
    public async Task Handle_DesignacaoRevogada_RecusaSemConsultarOuSalvar()
    {
        _verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(c => DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, c.Arg<PermissionRequirement>(), c.Arg<ResourceContext?>()));
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto");
        resultado.Error!.Code.Should().Be("uniplus.selecao.ato_da_banca.designacao_mudou");
        await _leitor.DidNotReceiveWithAnyArgs().ObterParaDecisaoAsync(default, default, default!, default, default);
        _decisoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_AoDecidir_TravaProcessoEBancaAntesDeConferirAcesso()
    {
        await DecidirAsync("Texto");
        Received.InOrder(() =>
        {
            _ = _cenario.Processos.TravarAsync(_cenario.ProcessoId, default);
            _ = _composicoes.TravarParaDecidirAsync(_cenario.ProcessoId, _bancaDoAto, default);
            _ = _verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), default);
        });
    }

    [Fact]
    public async Task Handle_JustificativaInvalidaEConflitoAusente_AcumulaNaOrdem()
    {
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync(justificativa: null);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida, NotasDoEnemErrorCodes.ConflitoNaoEncontrado);
        await _decisoes.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default, default, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ConflitoInexistente_RecusaComCodigoDeNaoEncontrado()
    {
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto");
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ConflitoNaoEncontrado);
        await _decisoes.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_ConfiguracaoMudou_InterrompeAntesDaLeitura()
    {
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync(justificativa: null, versao: Guid.NewGuid());
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        await _leitor.DidNotReceiveWithAnyArgs().ObterParaDecisaoAsync(default, default, default!, default, default);
    }

    [Fact]
    public async Task Handle_FalhaNaTrava_InterrompeAntesDaLeitura()
    {
        _cenario.Processos.TravarAsync(_cenario.ProcessoId, default).Returns<Task>(_ => throw new InvalidOperationException("Falha fictícia"));
        Func<Task> acao = async () => await DecidirAsync(justificativa: null);
        await acao.Should().ThrowAsync<InvalidOperationException>();
        await _leitor.DidNotReceiveWithAnyArgs().ObterParaDecisaoAsync(default, default, default!, default, default);
        await _decisoes.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_LinhaForaDoConflito_RecusaSemConsultarDecisao()
    {
        var ocorrencia = Guid.NewGuid();
        ConfigurarConflito(ocorrencia, vigente: true);
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto", ocorrencia: ocorrencia, numeroDaLinha: 2);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.LinhaForaDoConflito);
        await _decisoes.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_EdicaoNaoAdmitida_ContinuaConferenciaDoConflito()
    {
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto", edicao: "2024");
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.EdicaoNaoAdmitida, NotasDoEnemErrorCodes.ConflitoNaoEncontrado);
    }

    [Fact]
    public async Task Handle_EdicaoNaoAdmitidaEForaDoPeriodo_RecusaEdicaoEContinuaConferenciaDoConflito()
    {
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto", edicao: "2024",
            agora: CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.EdicaoNaoAdmitida, NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.ConflitoNaoEncontrado);
    }

    [Fact]
    public async Task Handle_EtapaSemNotaDoEnem_ContinuaConferenciaDoConflito()
    {
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto", etapa: _cenario.EtapaSemEnem.Id);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.EtapaSemNotaDoEnem, NotasDoEnemErrorCodes.ConflitoNaoEncontrado);
    }

    [Fact]
    public async Task Handle_EtapaInexistente_ContinuaConferenciaDoConflito()
    {
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto", etapa: Guid.NewGuid());
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.EtapaNaoEncontrada, NotasDoEnemErrorCodes.ConflitoNaoEncontrado);
    }

    [Fact]
    public async Task Handle_ForaDoPeriodo_RecusaSemGravar()
    {
        var ocorrencia = Guid.NewGuid();
        ConfigurarConflito(ocorrencia, vigente: true);
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto", ocorrencia: ocorrencia,
            agora: CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase);
        _decisoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Fact]
    public async Task Handle_PrimeiraDecisao_GravaERetornaSemJustificativa()
    {
        var ocorrencia = Guid.NewGuid();
        ConfigurarConflito(ocorrencia, vigente: true);
        _usuario.UserId.Returns("conta-ficticia");
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(TextoSensivelCifrado.Reidratar([1, 2, 3]));
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Justificativa fictícia", ocorrencia: ocorrencia);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.NumeroDaLinha.Should().Be(1);
        System.Text.Json.JsonSerializer.Serialize(resultado.Value).Should().NotContain("Justificativa fictícia");
        _decisoes.Received(1).Adicionar(Arg.Is<DecisaoDoConflitoDoInep>(decisao => decisao.SubstituiId == null));
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ComJustificativa_RetornaJustificativaNula()
    {
        var ocorrencia = Guid.NewGuid();
        ConfigurarConflito(ocorrencia, vigente: true);
        _usuario.UserId.Returns("conta-ficticia");
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(TextoSensivelCifrado.Reidratar([1, 2, 3]));
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Justificativa fictícia", ocorrencia: ocorrencia);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Justificativa.Should().BeNull();
    }

    [Fact]
    public async Task Handle_JustificativaInvalidaForaDoPeriodoEConflitoAntigo_AcumulaNaOrdem()
    {
        var ocorrencia = Guid.NewGuid();
        ConfigurarConflito(ocorrencia, vigente: false);
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync(justificativa: null, ocorrencia: ocorrencia,
            agora: CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida,
            NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.ConflitoDeImportacaoQueNaoVale);
    }

    [Fact]
    public async Task Handle_CincoRecusasIndependentes_AcumulaNaOrdem()
    {
        Guid ocorrencia = ConfigurarUmaLinhaEliminada();
        ConflitoDoRetornoDoInep conflito = (await _leitor.ObterParaDecisaoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", ocorrencia, default))!;
        _leitor.ObterParaDecisaoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", ocorrencia, default).Returns(conflito with { Vigente = false });
        AvaliacaoDoConflito avaliacao = AvaliacaoDoConflito.Criar(conflito.Linhas[0].Id, ocorrencia, new(conflito.Inscricao.Id, 1, _cenario.OfertaTecnologica, "GERAL", new(600m, 1m)));
        TextoSensivelCifrado cifrado = TextoSensivelCifrado.Reidratar([1, 2, 3]);
        DecisaoDoConflitoDoInep anterior = DecisaoDoConflitoDoInep.Registrar(avaliacao, Guid.NewGuid(), Guid.NewGuid(), cifrado,
            new("conta-ficticia", registradoPorNome: null, CenarioDoEnemDeTeste.DepoisDoEncerramento), substituiId: null).Value!;
        _decisoes.ObterVigenteAsync(ocorrencia, _cenario.OfertaTecnologica, default).Returns(anterior);
        _cifrador.DecifrarAsync(cifrado, default).Returns(TextoSensivel.Criar("Texto"));
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto" + new string(' ', 500), ocorrencia: ocorrencia,
            agora: CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida,
            NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.ConflitoDeImportacaoQueNaoVale, NotasDoEnemErrorCodes.LinhaEliminadaNoCurso, NotasDoEnemErrorCodes.EscolhaRepetida);
    }

    [Fact]
    public async Task Handle_DecisaoSubstituta_ReferenciaAnterior()
    {
        var ocorrencia = Guid.NewGuid();
        AvaliacaoDoConflito avaliacao = ConfigurarConflito(ocorrencia, vigente: true);
        var cifrado = TextoSensivelCifrado.Reidratar([1, 2, 3]);
        DecisaoDoConflitoDoInep anterior = DecisaoDoConflitoDoInep.Registrar(avaliacao, Guid.NewGuid(), Guid.NewGuid(), cifrado,
            new("conta-ficticia", registradoPorNome: null, CenarioDoEnemDeTeste.DepoisDoEncerramento), substituiId: null).Value!;
        _decisoes.ObterVigenteAsync(ocorrencia, _cenario.OfertaTecnologica, default).Returns(anterior);
        _cifrador.DecifrarAsync(cifrado, default).Returns(TextoSensivel.Criar("Anterior"));
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(cifrado);
        _usuario.UserId.Returns("conta-ficticia");
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Nova", ocorrencia: ocorrencia);
        resultado.IsSuccess.Should().BeTrue();
        _decisoes.Received(1).Adicionar(Arg.Is<DecisaoDoConflitoDoInep>(decisao => decisao.SubstituiId == anterior.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ConcorrenciaAoSalvar_DescartaERetornaConflito(bool violacaoDeIndice)
    {
        Guid ocorrencia = Guid.NewGuid();
        ConfigurarConflito(ocorrencia, vigente: true);
        _usuario.UserId.Returns("conta-ficticia");
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(TextoSensivelCifrado.Reidratar([1, 2, 3]));
        Exception excecao = violacaoDeIndice
            ? new DbUpdateException("erro", new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: "ux_decisoes_do_conflito_do_inep_primeira"))
            : new DbUpdateConcurrencyException("erro");
        _unitOfWork.SalvarAlteracoesAsync(default).Returns<Task>(_ => throw excecao);
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Justificativa fictícia", ocorrencia: ocorrencia);
        resultado.Error!.Code.Should().Be("uniplus.concorrencia.conflito");
        resultado.Error.Message.Should().Be("Outra escolha de linha para este candidato e curso foi registrada ao mesmo tempo. Confira a escolha atual e repita a operação.");
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Handle_TodasAsLinhasEliminadas_RecusaSemGravar(int numero)
    {
        Guid ocorrencia = ConfigurarLinhasEliminadas();
        _usuario.UserId.Returns("conta-ficticia");
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(TextoSensivelCifrado.Reidratar([1, 2, 3]));
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto", ocorrencia: ocorrencia, numeroDaLinha: numero);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain("NotasDoEnem.LinhaEliminadaNoCurso");
        _decisoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public async Task Handle_UmaLinhaEliminada_AceitaSomenteOutra(int numero, bool aceita)
    {
        Guid ocorrencia = ConfigurarUmaLinhaEliminada();
        _usuario.UserId.Returns("conta-ficticia");
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(TextoSensivelCifrado.Reidratar([1, 2, 3]));
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto", ocorrencia: ocorrencia, numeroDaLinha: numero);
        resultado.IsSuccess.Should().Be(aceita);
        if (!aceita) resultado.Errors.Select(erro => erro.Error.Code).Should().Contain("NotasDoEnem.LinhaEliminadaNoCurso");
        if (!aceita) _decisoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Fact]
    public async Task Handle_EscopoRecusado_NaoConfereEliminacao()
    {
        Guid ocorrencia = ConfigurarUmaLinhaEliminada();
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync(null, ocorrencia: ocorrencia, edicao: "2024");
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(NotasDoEnemErrorCodes.EdicaoNaoAdmitida);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida);
        resultado.Errors.Select(erro => erro.Error.Code).Should().NotContain("NotasDoEnem.LinhaEliminadaNoCurso");
        _decisoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_LinhaEliminadaEmUmCurso_AceitaOndeConcorre(bool outroCurso)
    {
        Guid ocorrencia = ConfigurarLinhaComNotasPorCurso();
        _ofertaEscolhida = outroCurso ? _cenario.OfertaHumanistica : _cenario.OfertaTecnologica;
        _usuario.UserId.Returns("conta-ficticia");
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(TextoSensivelCifrado.Reidratar([1, 2, 3]));
        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Texto", ocorrencia: ocorrencia);
        resultado.IsSuccess.Should().Be(outroCurso);
        if (!outroCurso) resultado.Errors.Select(erro => erro.Error.Code).Should().Contain("NotasDoEnem.LinhaEliminadaNoCurso");
        if (!outroCurso) _decisoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    private Guid ConfigurarLinhaComNotasPorCurso()
    {
        ConfiguracaoPublicada configuracao = ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(_cenario.EtapaDoEnem.Id, 5));
        _cenario.ConfigurarEliminacao(configuracao.Avaliacao.Classificacao!);
        Guid ocorrencia = Guid.NewGuid();
        LinhaDoConflito linha = new(Guid.NewGuid(), 1, "fictício", [], [new(_cenario.OfertaTecnologica, "A", 4, 1), new(_cenario.OfertaHumanistica, "B", 8, 1)]);
        ConflitoDoRetornoDoInep conflito = new(ocorrencia, Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [_cenario.OfertaTecnologica, _cenario.OfertaHumanistica], [linha], []);
        _leitor.ObterParaDecisaoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", ocorrencia, default).Returns(conflito);
        return ocorrencia;
    }

    private Guid ConfigurarUmaLinhaEliminada()
    {
        ConfiguracaoPublicada configuracao = ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400));
        _cenario.ConfigurarEliminacao(configuracao.Avaliacao.Classificacao!);
        Guid ocorrencia = Guid.NewGuid();
        LinhaDoConflito valida = new(Guid.NewGuid(), 2, "fictício", [new("REDACAO", 500, SituacaoDaProvaNoEnem.Presente)], [new(_cenario.OfertaTecnologica, "GERAL", 600, 1)]);
        ConflitoDoRetornoDoInep conflito = new(ocorrencia, Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [_cenario.OfertaTecnologica], [LinhaEliminada(1), valida], []);
        _leitor.ObterParaDecisaoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", ocorrencia, default).Returns(conflito);
        _leitor.ObterParaDecisaoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2024", ocorrencia, default).Returns(conflito);
        return ocorrencia;
    }

    private Guid ConfigurarLinhasEliminadas()
    {
        ConfiguracaoPublicada configuracao = ConflitoDoRetornoDoInepMontadorTests.ConfiguracaoComEliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400));
        _cenario.ConfigurarEliminacao(configuracao.Avaliacao.Classificacao!);
        Guid ocorrencia = Guid.NewGuid();
        LinhaDoConflito[] linhas = [LinhaEliminada(1), LinhaEliminada(2)];
        ConflitoDoRetornoDoInep conflito = new(ocorrencia, Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [_cenario.OfertaTecnologica], linhas, []);
        _leitor.ObterParaDecisaoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", ocorrencia, default).Returns(conflito);
        return ocorrencia;
    }

    [Theory]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar, false)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo, true)]
    public async Task Handle_TrocaDeLinhaDepoisDoResultadoDaClassificacao_SoOPreliminarImpede(PapelDaPublicacaoPrevista papel, bool aceita)
    {
        var ocorrencia = Guid.NewGuid();
        ConfigurarEscolhaVigenteEmOutraLinha(ocorrencia);
        _cenario.PublicarResultadoDaClassificacao(papel);

        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Nova", ocorrencia: ocorrencia);

        resultado.IsSuccess.Should().Be(aceita);
        if (!aceita) resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.EscolhaDaLinhaDepoisDaPublicacao);
        _decisoes.Received(aceita ? 1 : 0).Adicionar(Arg.Any<DecisaoDoConflitoDoInep>());
        await _unitOfWork.Received(aceita ? 1 : 0).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PrimeiraEscolhaDepoisDoPreliminar_Aceita()
    {
        var ocorrencia = Guid.NewGuid();
        ConfigurarConflito(ocorrencia, vigente: true);
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(TextoSensivelCifrado.Reidratar([1, 2, 3]));
        _usuario.UserId.Returns("conta-ficticia");
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);

        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Primeira", ocorrencia: ocorrencia);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact]
    public async Task Handle_MesmaLinhaComOutraJustificativaDepoisDoPreliminar_Aceita()
    {
        var ocorrencia = Guid.NewGuid();
        ConfigurarEscolhaVigente(ocorrencia, ConfigurarConflito(ocorrencia, vigente: true));
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);

        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync("Nova", ocorrencia: ocorrencia);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Theory]
    [InlineData(false, new[] { NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida, NotasDoEnemErrorCodes.ForaDoPeriodoDaFase })]
    [InlineData(true, new[] { NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida, NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.EscolhaDaLinhaDepoisDaPublicacao })]
    public async Task Handle_JustificativaInvalidaForaDoPeriodoDepoisDoPreliminar_AcumulaATrocaSoQuandoALinhaMuda(bool outraLinha, string[] recusas)
    {
        var ocorrencia = Guid.NewGuid();
        if (outraLinha) ConfigurarEscolhaVigenteEmOutraLinha(ocorrencia);
        else ConfigurarEscolhaVigente(ocorrencia, ConfigurarConflito(ocorrencia, vigente: true));
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);

        Result<DecisaoVigenteDoConflitoDto> resultado = await DecidirAsync(justificativa: null, ocorrencia: ocorrencia,
            agora: CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));

        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(recusas);
    }

    private void ConfigurarEscolhaVigenteEmOutraLinha(Guid ocorrencia)
    {
        ConfigurarConflito(ocorrencia, vigente: true);
        ConfigurarEscolhaVigente(ocorrencia, AvaliacaoDoConflito.Criar(Guid.NewGuid(), ocorrencia,
            new(Guid.NewGuid(), 2, _cenario.OfertaTecnologica, "GERAL", new(600m, 1m))));
    }

    private void ConfigurarEscolhaVigente(Guid ocorrencia, AvaliacaoDoConflito avaliacao)
    {
        var cifrado = TextoSensivelCifrado.Reidratar([1, 2, 3]);
        DecisaoDoConflitoDoInep anterior = DecisaoDoConflitoDoInep.Registrar(avaliacao, Guid.NewGuid(), Guid.NewGuid(), cifrado,
            new("conta-ficticia", registradoPorNome: null, CenarioDoEnemDeTeste.DepoisDoEncerramento), substituiId: null).Value!;
        _decisoes.ObterVigenteAsync(ocorrencia, _cenario.OfertaTecnologica, default).Returns(anterior);
        _cifrador.DecifrarAsync(cifrado, default).Returns(TextoSensivel.Criar("Anterior"));
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(cifrado);
        _usuario.UserId.Returns("conta-ficticia");
    }

    private LinhaDoConflito LinhaEliminada(int numero) => new(Guid.NewGuid(), numero, "fictício",
        [new("REDACAO", 100, SituacaoDaProvaNoEnem.Presente)], [new(_cenario.OfertaTecnologica, "GERAL", 600, 1)]);

    private AvaliacaoDoConflito ConfigurarConflito(Guid ocorrencia, bool vigente)
    {
        LinhaDoConflito linha = new(Guid.NewGuid(), 1, "dado fictício", [],
            [new(_cenario.OfertaTecnologica, "GERAL", 600m, 1m)]);
        ConflitoDoRetornoDoInep conflito = new(ocorrencia, Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), vigente, [_cenario.OfertaTecnologica], [linha], []);
        _leitor.ObterParaDecisaoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", ocorrencia, default).Returns(conflito);
        return AvaliacaoDoConflito.Criar(linha.Id, ocorrencia, new(conflito.Inscricao.Id, 1, _cenario.OfertaTecnologica, "GERAL", new(600m, 1m)));
    }

    private Task<Result<DecisaoVigenteDoConflitoDto>> DecidirAsync(string? justificativa, Guid? versao = null, Guid? ocorrencia = null, DateTimeOffset? agora = null, int numeroDaLinha = 1, string edicao = "2025", Guid? etapa = null)
    {
        DateTimeOffset instante = agora ?? CenarioDoEnemDeTeste.DepoisDoEncerramento;
        DecidirConflitoDoRetornoDoInepCommand command = new(_cenario.ProcessoId, etapa ?? _cenario.EtapaDoEnem.Id, edicao,
            _cenario.AtoAutorizado(versao), ocorrencia ?? Guid.NewGuid(), _ofertaEscolhida ?? _cenario.OfertaTecnologica, numeroDaLinha, justificativa);
        _bancaDoAto = command.AtoAutorizado.Vinculos.BancaId;
        GravacaoDaDecisaoDoConflito gravacao = new(_cifrador, new ComparacaoDoParecer(_cifrador), _decisoes, _usuario);
        OrquestradorDaDecisaoDoConflito orquestrador = new(_cenario.Escopos(instante), _leitor,
            gravacao, _unitOfWork, new RelogioFixo(instante), _verificador, _cenario.Preliminar());
        return DecidirConflitoDoRetornoDoInepCommandHandler.Handle(command, orquestrador, _cenario.Processos, _composicoes, default);
    }
}
