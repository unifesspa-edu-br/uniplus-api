namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

public sealed class AtualizarSalasDaSessaoHandlerTests
{
    private readonly IAtualizacaoDasSalas _atualizacao = Substitute.For<IAtualizacaoDasSalas>();
    private readonly AtualizarSalasDaSessao _mensagem = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public async Task Handle_ComData_DevolveMensagemParaNovaEntrega()
    {
        DateTimeOffset data = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        _atualizacao.AtualizarAsync(_mensagem, Arg.Any<CancellationToken>()).Returns(data);
        AtualizarSalasDaSessao? resultado = await Atualizar();
        Assert.Equal(_mensagem with { NaoAntesDe = data }, resultado);
    }

    [Fact]
    public async Task Handle_SemData_NaoDevolveMensagem()
    {
        _atualizacao.AtualizarAsync(_mensagem, Arg.Any<CancellationToken>()).Returns((DateTimeOffset?)null);
        Assert.Null(await Atualizar());
    }

    private Task<AtualizarSalasDaSessao?> Atualizar() =>
        AtualizarSalasDaSessaoHandler.Handle(_mensagem, _atualizacao, CancellationToken.None);
}
