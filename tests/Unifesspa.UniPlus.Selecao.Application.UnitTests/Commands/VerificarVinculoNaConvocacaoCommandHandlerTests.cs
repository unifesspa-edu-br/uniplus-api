namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class VerificarVinculoNaConvocacaoCommandHandlerTests
{
    private readonly CenarioDaVerificacaoDoVinculo _cenario = new();

    private CenarioDoRascunhoDaConvocacao Convocacao => _cenario.Convocacao;

    [Fact(DisplayName = "Quem não é dono, a inscrição cancelada, a convocação de outro e o prazo são recusados nesta ordem, sem consultar")]
    public async Task Handle_TudoErrado_RecusaNaOrdem()
    {
        Convocacao.Situacao = SituacaoInscricao.Cancelada;
        Convocacao.ConvocacaoPedida = Guid.CreateVersion7();
        Convocacao.Agora = CenarioDoRascunhoDaConvocacao.Fim.AddDays(1);

        await RecusaAsync(InscricaoErrorCodes.InscricaoCancelada);
        Convocacao.Situacao = SituacaoInscricao.Enviada;
        await RecusaAsync(PreenchimentoDaConvocacaoErrorCodes.ConvocacaoNaoEncontrada);
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        await RecusaAsync(FormularioProcessoErrorCodes.EnvioForaDoPrazo);

        await _cenario.SemConsultaNemGravacaoAsync();
    }

    [Fact(DisplayName = "Nenhum documento depende do vínculo: não se aplica, mesmo fora do prazo, sem consultar")]
    public async Task Handle_NenhumDocumentoDepende_NaoSeAplica()
    {
        CenarioDaVerificacaoDoVinculo cenario = new(citaOVinculo: false);
        cenario.Convocacao.Agora = CenarioDoRascunhoDaConvocacao.Fim.AddDays(1);

        ConsultaDeVinculoDto resposta = (await cenario.VerificarAsync()).Value!;

        Conferir(resposta, SituacaoDoVinculoAtivo.NaoSeAplica, consultadaEm: null, podeVerificar: false);
        await cenario.SemConsultaNemGravacaoAsync();
    }

    [Theory(DisplayName = "A resposta já guardada volta sem consultar de novo, mesmo com o prazo encerrado")]
    [InlineData(true, SituacaoDoVinculoAtivo.ComVinculo)]
    [InlineData(false, SituacaoDoVinculoAtivo.SemVinculo)]
    public async Task Handle_JaGuardada_NaoConsulta(bool possui, SituacaoDoVinculoAtivo situacao)
    {
        DateTimeOffset antes = CenarioDoRascunhoDaConvocacao.Inicio.AddHours(1);
        _cenario.Guardada(new VinculoVerificado(possui, antes));
        Convocacao.Agora = CenarioDoRascunhoDaConvocacao.Fim.AddDays(1);

        ConsultaDeVinculoDto resposta = (await _cenario.VerificarAsync()).Value!;

        Conferir(resposta, situacao, antes, podeVerificar: false);
        await _cenario.SemConsultaNemGravacaoAsync();
    }

    [Fact(DisplayName = "Consulta com o CPF da inscrição e guarda, para a chamada, o que o sistema acadêmico respondeu e quando")]
    public async Task Handle_SemResposta_ConsultaEGuarda()
    {
        _cenario.Responder(possui: true);

        ConsultaDeVinculoDto resposta = (await _cenario.VerificarAsync()).Value!;

        Conferir(resposta, SituacaoDoVinculoAtivo.ComVinculo, Convocacao.Agora, podeVerificar: false);
        await _cenario.Consulta.Received(1).ConsultarAsync(
            Arg.Is<IReadOnlyCollection<Cpf>>(c => c.Single() == PersonasDeTeste.FernandaDrumond), Arg.Any<CancellationToken>());
        await Convocacao.Vinculos.Received(1).GuardarAsync(Arg.Is<ChamadaDaVerificacao>(c => c.Numero == 1),
            Arg.Is<IReadOnlyDictionary<Guid, bool>>(g => g.Count == 1 && g[Convocacao.InscricaoId]), Convocacao.Agora, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Vale o que ficou guardado, e não a resposta de quem perdeu a disputa com outro pedido")]
    public async Task Handle_OutroPedidoGuardouAntes_DevolveOGuardado()
    {
        DateTimeOffset doOutro = Convocacao.Agora.AddSeconds(-1);
        _cenario.Responder(possui: true, ficouGuardado: new VinculoVerificado(false, doOutro));

        Conferir((await _cenario.VerificarAsync()).Value!, SituacaoDoVinculoAtivo.SemVinculo, doOutro, podeVerificar: false);
    }

    [Fact(DisplayName = "Sem resposta do sistema acadêmico continua pendente, nada se guarda e a pessoa pode tentar de novo")]
    public async Task Handle_SistemaAcademicoNaoResponde_Pendente()
    {
        _cenario.NaoResponder();

        Conferir((await _cenario.VerificarAsync()).Value!, SituacaoDoVinculoAtivo.Pendente, consultadaEm: null, podeVerificar: true);
        await Convocacao.Vinculos.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "Se o prazo termina durante a espera sem resposta, continua pendente e a pessoa já não pode tentar de novo")]
    public async Task Handle_PrazoTerminaDuranteAEspera_NaoOfereceNovaTentativa()
    {
        Convocacao.Agora = CenarioDoRascunhoDaConvocacao.Fim.AddSeconds(-1);
        _cenario.NaoResponder(fimDaEspera: CenarioDoRascunhoDaConvocacao.Fim.AddMinutes(1));

        Conferir((await _cenario.VerificarAsync()).Value!, SituacaoDoVinculoAtivo.Pendente, consultadaEm: null, podeVerificar: false);
    }

    [Fact(DisplayName = "Sem resposta para este pedido, vale a que outro pedido guardou durante a espera")]
    public async Task Handle_NaoRespondeMasOutroGuardou_DevolveOGuardado()
    {
        VinculoVerificado doOutro = new(true, Convocacao.Agora);
        _cenario.NaoResponder(guardadaDuranteAEspera: doOutro);

        Conferir((await _cenario.VerificarAsync()).Value!, SituacaoDoVinculoAtivo.ComVinculo, doOutro.ConsultadaEm, podeVerificar: false);
    }

    [Fact(DisplayName = "Antes de o prazo abrir a verificação também é recusada, sem consultar")]
    public async Task Handle_AntesDoPrazo_Recusa()
    {
        Convocacao.Agora = CenarioDoRascunhoDaConvocacao.Inicio.AddMinutes(-1);

        await RecusaAsync(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
        await _cenario.SemConsultaNemGravacaoAsync();
    }

    private async Task RecusaAsync(string codigo) =>
        (await _cenario.VerificarAsync()).Errors.Select(static e => e.Error.Code).Should().Equal(codigo);

    private static void Conferir(
        ConsultaDeVinculoDto resposta, SituacaoDoVinculoAtivo situacao, DateTimeOffset? consultadaEm, bool podeVerificar)
    {
        resposta.Situacao.Should().Be(CodigoComRotulo<SituacaoDoVinculoAtivo>.De(situacao));
        resposta.ConsultadaEm.Should().Be(consultadaEm);
        resposta.PodeVerificar.Should().Be(podeVerificar);
    }
}
