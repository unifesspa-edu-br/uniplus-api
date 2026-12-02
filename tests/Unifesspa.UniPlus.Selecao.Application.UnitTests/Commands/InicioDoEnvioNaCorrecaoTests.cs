namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class InicioDoEnvioNaCorrecaoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact]
    public async Task Iniciar_FormularioEnviado_AvancaRevisaoEGravaCorrecao()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        int revisao = inscricao.Revisao;
        (await _cenario.Iniciar(_cenario.Laudo)).IsSuccess.Should().BeTrue();
        await _cenario.Inscricoes.Received(1).TentarAvancarRevisaoAsync(inscricao.Id, revisao, false, Arg.Any<CancellationToken>());
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
        await _cenario.Correcoes.Received(1).GravarAsync(Arg.Is<CorrecoesDaInscricao>(c => c.Novas.Count == 1), Arg.Any<CancellationToken>());
        await _cenario.Documentos.Received(1).AdicionarArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>());
        await _cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Iniciar_RevisaoAlterada_RecusaSemGravar()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        _cenario.Inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, false, Arg.Any<CancellationToken>()).Returns(false);
        (await _cenario.Iniciar(_cenario.Laudo)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.InscricaoAlterada);
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().AdicionarArquivoAsync(default!, default);
        await _cenario.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Iniciar_PrazoDoFormularioEncerrado_RecusaMesmoDuranteInscricoes()
    {
        _cenario.ComFormularioEnviado();
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1));
        (await _cenario.Iniciar(_cenario.Laudo)).Error!.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }

    [Fact]
    public async Task Iniciar_PeriodoDaInscricaoEncerrado_AceitaComPrazoDoFormularioAberto()
    {
        _cenario.ComFormularioEnviado();
        DateTimeOffset agora = DivulgacaoDeTeste.DentroDoPeriodo.AddMonths(1);
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, agora.AddDays(1));
        (await _cenario.Iniciar(_cenario.Laudo, agora: agora)).IsSuccess.Should().BeTrue();
    }
}
