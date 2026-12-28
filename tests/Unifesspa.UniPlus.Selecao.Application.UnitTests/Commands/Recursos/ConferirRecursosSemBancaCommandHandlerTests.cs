namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

public sealed class ConferirRecursosSemBancaCommandHandlerTests
{
    private readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();

    [Fact]
    public async Task Handle_SemExclusividade_NaoConsultaNemEnvia()
    {
        (PaginaDeRecursosConferida pagina, IEnumerable<object> mensagens) = await ConferirAsync(null);
        pagina.UltimoJulgamentoId.Should().BeNull();
        mensagens.Should().BeEmpty();
        await _julgamentos.DidNotReceive().ListarSemBancaAsync(Arg.Any<Guid?>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    private Task<(PaginaDeRecursosConferida Resposta, IEnumerable<object> Mensagens)> ConferirAsync(Guid? depoisDe) =>
        ConferirRecursosSemBancaCommandHandler.Handle(new(depoisDe), _julgamentos, null!,
            Options.Create(new EncaminhamentoAsBancasOptions { TamanhoDaPagina = 2 }),
            NullLogger.Instance, CancellationToken.None);
}
