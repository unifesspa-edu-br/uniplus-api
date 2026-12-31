namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Convocacoes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed class ConfirmarEmailDaBancaCommandHandlerTests
{
    private readonly CenarioDaConfirmacaoDoEmail _cenario = new();

    [Fact]
    public async Task Handle_CodigoCertoComBancas_PedeConvitesDasBancas()
    {
        Guid[] bancas = [Guid.NewGuid(), Guid.NewGuid()];
        _cenario.Agenda.ListarBancasDaConvocacaoEmSessoesFuturasAsync(
            _cenario.Convocacao.ProcessoId, _cenario.Convocacao.ConvocacaoId, _cenario.Agora, Arg.Any<CancellationToken>()).Returns(bancas);
        string codigo = await _cenario.ReceberCodigoAsync();
        (Result<ConfirmacaoDoEmailDto> resposta, IEnumerable<object> mensagens) = await _cenario.ConfirmarPeloHandlerAsync(codigo);
        resposta.IsSuccess.Should().BeTrue();
        RefazerConvitesDasBancas pedido = mensagens.Should().ContainSingle().Which.Should().BeOfType<RefazerConvitesDasBancas>().Subject;
        pedido.ProcessoSeletivoId.Should().Be(_cenario.Convocacao.ProcessoId);
        pedido.BancaIds.Should().Equal(bancas);
    }

    [Fact]
    public async Task Handle_CodigoCertoSemBanca_NaoPedeConvites()
    {
        string codigo = await _cenario.ReceberCodigoAsync();
        (Result<ConfirmacaoDoEmailDto> resposta, IEnumerable<object> mensagens) = await _cenario.ConfirmarPeloHandlerAsync(codigo);
        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_CodigoErrado_NaoPedeConvites()
    {
        string codigo = await _cenario.ReceberCodigoAsync();
        (Result<ConfirmacaoDoEmailDto> resposta, IEnumerable<object> mensagens) = await _cenario.ConfirmarPeloHandlerAsync(codigo == "00000000" ? "11111111" : "00000000");
        resposta.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
        await _cenario.Agenda.DidNotReceiveWithAnyArgs().ListarBancasDaConvocacaoEmSessoesFuturasAsync(default, default, default, default);
    }

    [Fact]
    public async Task Handle_EnderecoJaConfirmado_MantemRespostaDeSucesso()
    {
        _cenario.Salvar(CenarioDaConfirmacaoDoEmail.Endereco);
        _cenario.Agenda.ListarBancasDaConvocacaoEmSessoesFuturasAsync(
            _cenario.Convocacao.ProcessoId, _cenario.Convocacao.ConvocacaoId, _cenario.Agora, Arg.Any<CancellationToken>()).Returns([Guid.NewGuid()]);
        string codigo = await _cenario.ReceberCodigoAsync();
        await _cenario.ConfirmarPeloHandlerAsync(codigo);
        (Result<ConfirmacaoDoEmailDto> resposta, IEnumerable<object> mensagens) = await _cenario.ConfirmarPeloHandlerAsync("incorreto");
        resposta.IsSuccess.Should().BeTrue();
        resposta.Value!.Situacao.Codigo.Should().Be("CONFIRMADO");
        mensagens.Should().BeEmpty();
        await _cenario.Agenda.Received(1).ListarBancasDaConvocacaoEmSessoesFuturasAsync(
            _cenario.Convocacao.ProcessoId, _cenario.Convocacao.ConvocacaoId, _cenario.Agora, Arg.Any<CancellationToken>());
    }
}
