namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ChamadaAVerificarTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly IUnidadeDaFaseNaVersaoVigente _fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
    private readonly IChamadasPublicadasReader _chamadas = Substitute.For<IChamadasPublicadasReader>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();
    private readonly Guid _processo = Guid.NewGuid();
    private readonly Guid _fase = Guid.NewGuid();
    private readonly Guid _chamada = Guid.NewGuid();

    [Theory(DisplayName = "A chamada excluída ou de outra fase não é encontrada")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Obter_ChamadaExcluidaOuDeOutraFase_NaoEncontrada(bool excluida, bool outraFase)
    {
        Preparar(CenarioDaVerificacaoDoVinculo.VersaoComDocumentoQueDependeDoVinculo(), excluida, outraFase);
        (await ObterAsync()).Error!.Code.Should().Be(ChamadaDoProcessoErrorCodes.NaoEncontrada);
        await _processos.DidNotReceiveWithAnyArgs().ObterVersoesAsync(default, default);
    }

    [Fact(DisplayName = "A chamada ainda não publicada não é encontrada")]
    public async Task Obter_AntesDaPublicacao_NaoEncontrada()
    {
        Preparar(CenarioDaVerificacaoDoVinculo.VersaoComDocumentoQueDependeDoVinculo());
        _relogio.GetUtcNow().Returns(Inicio.AddDays(-3));
        (await ObterAsync()).Error!.Code.Should().Be(ChamadaDoProcessoErrorCodes.NaoEncontrada);
    }

    [Fact(DisplayName = "Sem documento que dependa do vínculo, a verificação não se aplica")]
    public async Task Obter_SemDocumentoDependente_NaoSeAplica()
    {
        Preparar(CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario());
        Result<ChamadaPublicadaView?> resultado = await ObterAsync();
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeNull();
    }

    [Theory(DisplayName = "Vale desde a publicação da chamada até o instante final do prazo de envio")]
    [InlineData(-1)]
    [InlineData(5)]
    public async Task Obter_AntesDoInicioOuNoFim_Admite(int dias)
    {
        Preparar(CenarioDaVerificacaoDoVinculo.VersaoComDocumentoQueDependeDoVinculo());
        _relogio.GetUtcNow().Returns(Inicio.AddDays(dias));
        (await ObterAsync()).Value.Should().NotBeNull();
    }

    [Fact(DisplayName = "Depois do prazo de envio, o pedido é recusado")]
    public async Task Obter_DepoisDoFim_RecusaPrazoEncerrado()
    {
        Preparar(CenarioDaVerificacaoDoVinculo.VersaoComDocumentoQueDependeDoVinculo());
        _relogio.GetUtcNow().Returns(Inicio.AddDays(5).AddSeconds(1));
        (await ObterAsync()).Error!.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }

    [Fact(DisplayName = "Quando não se aplica, a resposta é zero e nenhum convocado é lido")]
    public async Task Handle_SemDocumentoDependente_NaoLeConvocados()
    {
        Preparar(CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario());
        IConvocacaoReader convocacoes = Substitute.For<IConvocacaoReader>();
        IConsultasDeVinculoRepository guardadas = Substitute.For<IConsultasDeVinculoRepository>();
        VerificacaoDoVinculoDosConvocados verificacao = new(convocacoes, guardadas, Substitute.For<Unifesspa.UniPlus.Selecao.Contracts.IAcessoNaFaseDoProcesso>(),
            Substitute.For<ICpfsDasInscricoes>(), new ConsultaDoVinculoPorChamada(new(Substitute.For<IConsultaDoVinculoAtivo>(), _relogio), guardadas, _relogio));
        ChamadaAVerificar chamada = new(_fases, _chamadas, _processos, _codecs, _relogio, new RelogioDoEnvio(_relogio, DivulgacaoDeTeste.Fuso()));
        (await VerificarVinculoDosConvocadosCommandHandler.Handle(new(_processo, _fase, _chamada), chamada, verificacao, default))
            .Value.Should().Be(new Unifesspa.UniPlus.Selecao.Application.DTOs.VerificacaoDosConvocadosDto(0, 0));
        convocacoes.ReceivedCalls().Should().BeEmpty();
    }

    private Task<Result<ChamadaPublicadaView?>> ObterAsync() => new ChamadaAVerificar(_fases, _chamadas, _processos, _codecs,
        _relogio, new RelogioDoEnvio(_relogio, DivulgacaoDeTeste.Fuso())).ObterAsync(new(_processo, _fase, _chamada), default);

    private void Preparar(EnvelopeReidratado lida, bool excluida = false, bool outraFase = false)
    {
        DocumentoCongelado documento = new(Encoding.UTF8.GetBytes("{}"), "0.0.22", "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(_processo, documento, Guid.NewGuid(), "conta-de-teste", Inicio.AddDays(-30));
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(lida));
        _processos.ObterVersoesAsync(_processo, default).Returns([versao]);
        Guid formularioFase = lida.Configuracao.Coleta.Formularios[0].FaseId!.Value;
        string chave = lida.Configuracao.Cronograma.CronogramaFases.Single(f => f.Id == formularioFase).Chave.Valor;
        _fases.DoProcessoAsync(_processo, default).Returns([Fase(chave)]);
        _chamadas.DoProcessoAsync(_processo, default).Returns([new(_chamada, 1, outraFase ? "outra" : chave, versao.Id,
            Inicio.AddDays(-2), Inicio, Inicio.AddDays(5), excluida)]);
        _relogio.GetUtcNow().Returns(Inicio);
    }

    private FaseDaVersaoPublicada Fase(string chave) => new()
    {
        Id = _fase,
        TipoFaseOrigemId = Guid.NewGuid(),
        Codigo = "habilitacao",
        Chave = chave,
        TipoFaseNome = "Habilitação",
        Periodo = new(Inicio, Inicio.AddDays(5)),
        Posicao = new(1, false),
    };
}
