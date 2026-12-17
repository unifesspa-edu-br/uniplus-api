namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A geração do arquivo de envio ao INEP: o escopo vem da versão divulgada, o leiaute é do tipo
/// certo e o registro da geração guarda só o total, nunca os CPFs.
/// </summary>
public sealed class GerarEnvioAoInepCommandHandlerTests
{
    private const string Edicao = "2025";

    private readonly CenarioDoEnemDeTeste _cenario = new(Edicao);
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();

    public GerarEnvioAoInepCommandHandlerTests()
    {
        _usuario.UserId.Returns("conta-admin");
    }

    private Task<Result<GeracaoDeEnvioDto>> Gerar(
        Guid? etapa = null, string edicao = Edicao, string? leiaute = "INEP_ENEM_ENVIO", string? versao = "v1", DateTimeOffset? agora = null) =>
        Gerar(
            new GerarEnvioAoInepCommand(_cenario.ProcessoId, etapa ?? _cenario.EtapaDoEnem.Id, edicao, _cenario.AtoAutorizado(), leiaute, versao),
            _cenario.Certame, agora ?? CenarioDoEnemDeTeste.DepoisDoEncerramento);

    private void Inscritos(params string[] cpfs) =>
        _inscritos.ListarIdsDasInscricoesAsync(_cenario.ProcessoId, Edicao, Arg.Any<CancellationToken>()).Returns(cpfs.Select(_ => Guid.NewGuid()).Order().ToArray());

    private Task<Result<GeracaoDeEnvioDto>> Gerar(GerarEnvioAoInepCommand command, ICertameDivulgadoRepository certame, DateTimeOffset agora)
    {
        ResolvedorDoEscopoDeNotasDoEnem escopos = _cenario.Escopos(agora);
        GeracaoDoEnvioAoInep geracao = new(escopos, _inscritos, _geracoes, _usuario, new ResolvedorFusoDeTeste());
        return GerarEnvioAoInepCommandHandler.Handle(command, geracao, _cenario.Processos, _unitOfWork,
            new RelogioFixo(agora), NullLogger.Instance, CancellationToken.None);
    }

    [Fact(DisplayName = "registra o envio e suas partes sem ler CPFs")]
    public async Task Gerar_CaminhoFeliz()
    {
        string[] cpfs = [.. PersonasDeTeste.Candidatas.Take(3).Select(p => p.Cpf)];
        Inscritos(cpfs[2], cpfs[0], cpfs[1]);

        Result<GeracaoDeEnvioDto> resultado = await Gerar();

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Partes.Should().ContainSingle().Which.TotalDeCpfs.Should().Be(3);
        await _inscritos.DidNotReceiveWithAnyArgs().ListarCpfsDasInscricoesAsync(default!, default);
        await _geracoes.Received(1).AdicionarAsync(
            Arg.Is<GeracaoDeEnvioAoInep>(g => g.TotalDeCpfs == 3 && g.Partes.Count == 1 && g.EdicaoCodigo == Edicao && g.GeradoPor == "conta-admin"),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        _cenario.ProcessoVivoNaoFoiConsultado();
    }

    [Fact(DisplayName = "o envio gravado leva a fase, a versão da configuração e a banca do ato autorizado")]
    public async Task Gerar_AtoAutorizado_GravaAOrigemDoAto()
    {
        Inscritos(PersonasDeTeste.Candidatas[0].Cpf);
        AtoAutorizadoDaBanca ato = _cenario.AtoAutorizado();

        Result<GeracaoDeEnvioDto> resultado = await Gerar(
            new GerarEnvioAoInepCommand(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, ato, "INEP_ENEM_ENVIO", "v1"),
            _cenario.Certame, CenarioDoEnemDeTeste.DepoisDoEncerramento);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await _geracoes.Received(1).AdicionarAsync(
            Arg.Is<GeracaoDeEnvioAoInep>(g => g.Origem == new OrigemDoAtoDaBanca(ato.TipoFaseOrigemId, _cenario.VersaoId, ato.Vinculos.BancaId)),
            Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "edição sem inscrição enviada é recusada e nada é gravado")]
    public async Task Gerar_EdicaoSemInscritos_Recusa()
    {
        Inscritos();

        Result<GeracaoDeEnvioDto> resultado = await Gerar();

        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EdicaoSemInscritos);
        await _geracoes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact(DisplayName = "etapa de outro processo, etapa sem nota do ENEM, edição não admitida e leiaute errado são recusados")]
    public async Task Gerar_EscopoInvalido_Recusa()
    {
        Inscritos(PersonasDeTeste.Candidatas[0].Cpf);

        (await Gerar(etapa: Guid.CreateVersion7())).Error!.Code.Should().Be(NotasDoEnemErrorCodes.EtapaNaoEncontrada);
        (await Gerar(etapa: _cenario.EtapaSemEnem.Id)).Error!.Code.Should().Be(NotasDoEnemErrorCodes.EtapaSemNotaDoEnem);
        (await Gerar(edicao: "2024")).Error!.Code.Should().Be(NotasDoEnemErrorCodes.EdicaoNaoAdmitida);
        (await Gerar(leiaute: "INEP_ENEM_RETORNO")).Error!.Code.Should().Be(NotasDoEnemErrorCodes.LeiauteIndisponivel);
        (await Gerar(versao: "v9")).Error!.Code.Should().Be(NotasDoEnemErrorCodes.LeiauteIndisponivel);
        (await Gerar(leiaute: null, versao: null)).Error!.Code.Should().Be(NotasDoEnemErrorCodes.LeiauteIndisponivel);
        await _geracoes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact(DisplayName = "o escopo sai da versão divulgada: o que só o rascunho da retificação muda não conta")]
    public async Task Gerar_EscopoPelaVersaoDivulgada_IgnoraOProcessoVivo()
    {
        Inscritos(PersonasDeTeste.Candidatas[0].Cpf);
        // A edição 2026 existiria apenas no rascunho aberto; a divulgada só admite 2025.
        Result<GeracaoDeEnvioDto> aceita = await Gerar();
        Result<GeracaoDeEnvioDto> recusada = await Gerar(edicao: "2026");

        aceita.IsSuccess.Should().BeTrue();
        recusada.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EdicaoNaoAdmitida);
        _cenario.ProcessoVivoNaoFoiConsultado();
    }

    [Fact(DisplayName = "processo sem versão divulgada é recusado")]
    public async Task Gerar_SemVersaoDivulgada_Recusa()
    {
        _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        Selecao.Domain.Interfaces.ICertameDivulgadoRepository semDivulgacao = Substitute.For<Selecao.Domain.Interfaces.ICertameDivulgadoRepository>();

        Result<GeracaoDeEnvioDto> resultado = await Gerar(
            new GerarEnvioAoInepCommand(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, _cenario.AtoAutorizado(), "INEP_ENEM_ENVIO", "v1"),
            semDivulgacao, CenarioDoEnemDeTeste.DepoisDoEncerramento);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact(DisplayName = "com as inscrições abertas, no último instante inclusive, o envio é recusado com a data de encerramento e nada é gravado")]
    public async Task Gerar_InscricoesAbertas_Recusa()
    {
        Inscritos(PersonasDeTeste.Candidatas[0].Cpf);

        foreach (DateTimeOffset agora in new[] { DivulgacaoDeTeste.FimDoPeriodo.AddDays(-5), DivulgacaoDeTeste.FimDoPeriodo })
        {
            Result<GeracaoDeEnvioDto> resultado = await Gerar(agora: agora);

            resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.InscricoesEmAndamento);
            resultado.Error.Message.Should().Contain("30/01/2026 às 21h00");
        }

        await _geracoes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "um instante depois do encerramento das inscrições o envio é gerado")]
    public async Task Gerar_LogoDepoisDoEncerramento_Gera()
    {
        Inscritos(PersonasDeTeste.Candidatas[0].Cpf);

        Result<GeracaoDeEnvioDto> resultado = await Gerar(agora: DivulgacaoDeTeste.FimDoPeriodo.AddTicks(1));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "a retificação que prorroga as inscrições adia o envio")]
    public async Task Gerar_InscricoesProrrogadas_Recusa()
    {
        Inscritos(PersonasDeTeste.Candidatas[0].Cpf);
        DateTimeOffset novoFim = DivulgacaoDeTeste.FimDoPeriodo.AddDays(7);
        _cenario.ProrrogarInscricoesAte(novoFim);

        (await Gerar(agora: DivulgacaoDeTeste.FimDoPeriodo.AddDays(1))).Error!.Code.Should().Be(NotasDoEnemErrorCodes.InscricoesEmAndamento);
        (await Gerar(agora: novoFim.AddDays(1))).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "a retificação divulgada depois da primeira conferência e antes da gravação adia o envio")]
    public async Task Gerar_ProrrogadaDuranteATrava_Recusa()
    {
        Inscritos(PersonasDeTeste.Candidatas[0].Cpf);
        _cenario.Processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _cenario.ProrrogarInscricoesAte(DivulgacaoDeTeste.FimDoPeriodo.AddDays(7));
                return Task.CompletedTask;
            });

        Result<GeracaoDeEnvioDto> resultado = await Gerar();

        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.InscricoesEmAndamento);
        await _geracoes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact(DisplayName = "a retificação que passa a vigorar depois da autorização recusa o envio com a configuração mudou, e nada é gravado")]
    public async Task Gerar_ConfiguracaoMudouDepoisDaAutorizacao_RecusaSemGravar()
    {
        Inscritos(PersonasDeTeste.Candidatas[0].Cpf);
        DateTimeOffset vigora = CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(10);
        _cenario.PublicarRetificacao(vigora, DivulgacaoDeTeste.FimDoPeriodo);

        Result<GeracaoDeEnvioDto> resultado = await Gerar(agora: vigora.AddMinutes(1));

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        await _geracoes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "a retificação que passa a vigorar enquanto o processo é bloqueado é recusada com a configuração mudou antes de ler os inscritos")]
    public async Task Gerar_ConfiguracaoMudouDuranteATrava_RecusaAntesDeLerOsInscritos()
    {
        Inscritos(PersonasDeTeste.Candidatas[0].Cpf);
        DateTimeOffset agora = CenarioDoEnemDeTeste.DepoisDoEncerramento;
        _cenario.Processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _cenario.PublicarRetificacao(agora, DivulgacaoDeTeste.FimDoPeriodo);
                return Task.CompletedTask;
            });

        Result<GeracaoDeEnvioDto> resultado = await Gerar(agora: agora);

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        await _inscritos.DidNotReceiveWithAnyArgs().ListarIdsDasInscricoesAsync(default, default!, default);
        await _geracoes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }
}
