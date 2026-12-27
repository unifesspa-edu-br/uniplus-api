namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EncaminharRecursoSemBancaHandlerTests
{
    private readonly CenarioDoEncaminhamento _cenario = new();

    [Fact]
    public async Task Handle_ComBancaAutomatica_EncaminhaESalva()
    {
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        _cenario.Recorrer(julgamento, RecursoContraAClassificacaoDoPsr.Fim, Guid.CreateVersion7());
        _cenario.Vigora(julgamento, CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr));
        await ConsumirAsync(julgamento);
        julgamento.EncaminhamentoAtual.Should().NotBeNull();
        await _cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        Received.InOrder(() => ChamadasEmOrdem(julgamento));
    }

    [Fact]
    public async Task Handle_ModoManual_NaoEncaminhaNemRegistraAviso()
    {
        CenarioDoRecursoDeUmaChamada chamada = new();
        chamada.Cenario.Modo(new FormaEmVigor(FormaDeEncaminhamento.Manual, 1));
        chamada.Convocar(chamada.Chamada, chamada.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = chamada.ComRecurso(chamada.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        chamada.Cenario.Julgamentos.ObterParaEncaminharAsync(default, default, default).ReturnsForAnyArgs(julgamento);
        await EncaminharRecursoSemBancaHandler.Handle(new(julgamento.ProcessoSeletivoId, julgamento.Id), chamada.Cenario.Processos,
            chamada.Cenario.Julgamentos, chamada.Cenario.Encaminhamento, chamada.Cenario.UnidadeDeTrabalho, CancellationToken.None);
        julgamento.EncaminhamentoAtual.Should().BeNull();
        chamada.Cenario.Logger.Registros.Should().BeEmpty();
        await chamada.Cenario.Formas.Received().ObterEmVigorAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await chamada.Cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_JaEncaminhado_NaoGrava()
    {
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        julgamento.Encaminhar(Guid.CreateVersion7(), Guid.CreateVersion7(), _cenario.Relogio.GetUtcNow());
        await ConsumirAsync(julgamento);
        await NaoGravouAsync();
    }

    [Fact]
    public async Task Handle_Decidido_NaoGrava()
    {
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        _cenario.Recorrer(julgamento, RecursoContraAClassificacaoDoPsr.Fim, Guid.CreateVersion7());
        await ConsumirAsync(JulgamentoDecididoDeTeste.Decidir(julgamento));
        await NaoGravouAsync();
    }

    [Fact]
    public async Task Handle_Inexistente_NaoGrava()
    {
        await EncaminharRecursoSemBancaHandler.Handle(new(Guid.CreateVersion7(), Guid.CreateVersion7()), _cenario.Processos,
            _cenario.Julgamentos, _cenario.Encaminhamento, _cenario.UnidadeDeTrabalho, CancellationToken.None);
        await NaoGravouAsync();
    }

    private Task ConsumirAsync(JulgamentoDeRecurso julgamento)
    {
        _cenario.Julgamentos.ObterParaEncaminharAsync(default, default, default).ReturnsForAnyArgs(julgamento);
        return EncaminharRecursoSemBancaHandler.Handle(new(julgamento.ProcessoSeletivoId, julgamento.Id), _cenario.Processos,
            _cenario.Julgamentos, _cenario.Encaminhamento, _cenario.UnidadeDeTrabalho, CancellationToken.None);
    }

    private void ChamadasEmOrdem(JulgamentoDeRecurso julgamento)
    {
        _ = _cenario.Processos.TravarParaLeituraAsync(julgamento.ProcessoSeletivoId, Arg.Any<CancellationToken>());
        _ = _cenario.Julgamentos.ObterParaEncaminharAsync(julgamento.ProcessoSeletivoId, julgamento.Id, Arg.Any<CancellationToken>());
        _ = _cenario.Julgamentos.PrepararGravacaoAsync(julgamento, Arg.Any<CancellationToken>());
        _ = _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private async Task NaoGravouAsync()
    {
        await _cenario.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await _cenario.Julgamentos.DidNotReceiveWithAnyArgs().PrepararGravacaoAsync(default!, default);
        _cenario.Logger.Registros.Should().BeEmpty();
    }
}
