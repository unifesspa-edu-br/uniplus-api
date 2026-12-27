namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

public sealed class ConferirRecursosSemBancaCommandHandlerTests
{
    private readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();

    [Fact]
    public async Task Handle_PaginaCheia_ContinuaPeloUltimoLido()
    {
        RecursoSemBanca primeiro = new(Guid.NewGuid(), Guid.NewGuid());
        RecursoSemBanca ultimo = new(Guid.NewGuid(), Guid.NewGuid());
        _julgamentos.TentarExclusividadeDosRecursosSemBancaAsync(Arg.Any<CancellationToken>()).Returns(true);
        _julgamentos.ListarSemBancaAsync(null, 2, Arg.Any<CancellationToken>()).Returns([primeiro, ultimo]);
        (PaginaDeRecursosConferida pagina, IEnumerable<object> mensagens) = await ConferirAsync(null);
        pagina.UltimoJulgamentoId.Should().Be(ultimo.JulgamentoId);
        mensagens.Should().Equal(new EncaminharRecursoSemBanca(primeiro.ProcessoSeletivoId, primeiro.JulgamentoId),
            new EncaminharRecursoSemBanca(ultimo.ProcessoSeletivoId, ultimo.JulgamentoId));
    }

    [Fact]
    public async Task Handle_PaginaParcial_EncerraAConferencia()
    {
        Guid anterior = Guid.NewGuid();
        RecursoSemBanca recurso = new(Guid.NewGuid(), Guid.NewGuid());
        _julgamentos.TentarExclusividadeDosRecursosSemBancaAsync(Arg.Any<CancellationToken>()).Returns(true);
        _julgamentos.ListarSemBancaAsync(anterior, 2, Arg.Any<CancellationToken>()).Returns([recurso]);
        (PaginaDeRecursosConferida pagina, IEnumerable<object> mensagens) = await ConferirAsync(anterior);
        pagina.UltimoJulgamentoId.Should().BeNull();
        mensagens.Should().Equal(new EncaminharRecursoSemBanca(recurso.ProcessoSeletivoId, recurso.JulgamentoId));
    }

    [Fact]
    public async Task Handle_SemExclusividade_NaoConsultaNemEnvia()
    {
        (PaginaDeRecursosConferida pagina, IEnumerable<object> mensagens) = await ConferirAsync(null);
        pagina.UltimoJulgamentoId.Should().BeNull();
        mensagens.Should().BeEmpty();
        await _julgamentos.DidNotReceive().ListarSemBancaAsync(Arg.Any<Guid?>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    private Task<(PaginaDeRecursosConferida Resposta, IEnumerable<object> Mensagens)> ConferirAsync(Guid? depoisDe) =>
        ConferirRecursosSemBancaCommandHandler.Handle(new(depoisDe), _julgamentos,
            Options.Create(new EncaminhamentoAsBancasOptions { TamanhoDaPagina = 2 }), CancellationToken.None);
}
