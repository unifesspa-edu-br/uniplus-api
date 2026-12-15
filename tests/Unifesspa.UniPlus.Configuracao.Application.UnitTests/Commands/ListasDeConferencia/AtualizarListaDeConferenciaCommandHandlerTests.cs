namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.ListasDeConferencia;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;

public sealed class AtualizarListaDeConferenciaCommandHandlerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_CondicoesVaziasOuOmitidas_RecusaSomenteListaVazia(bool vazias)
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar("LISTA", "Original", null, [new("a", "A")]).Value!;
        IListaDeConferenciaRepository repositorio = Substitute.For<IListaDeConferenciaRepository>();
        repositorio.ObterPorIdAsync(lista.Id, Arg.Any<CancellationToken>()).Returns(lista);
        AtualizarListaDeConferenciaCommand comando = new(lista.Id, "Alterada", null, [new("a", "A", vazias ? [] : null)]);
        Result resultado = await AtualizarListaDeConferenciaCommandHandler.Handle(comando, repositorio, Substitute.For<IDadoCandidatoRepository>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.IsSuccess.Should().Be(!vazias);
        if (vazias) resultado.Errors.Should().ContainSingle(e => e.Field == "itens[0].condicoes" && e.Error == LeituraDasCondicoesDoItem.AlternativasVazias);
        lista.Nome.Should().Be(vazias ? "Original" : "Alterada");
    }

    [Fact]
    public async Task Handle_ListaInexistenteECorpoInvalido_AcumulaRecusasSemGravar()
    {
        IListaDeConferenciaRepository repositorio = Substitute.For<IListaDeConferenciaRepository>();
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        AtualizarListaDeConferenciaCommand comando = new(Guid.NewGuid(), "", null, []);
        Result resultado = await AtualizarListaDeConferenciaCommandHandler.Handle(comando, repositorio, dados, unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(ListaDeConferenciaErrorCodes.NomeObrigatorio, ListaDeConferenciaErrorCodes.NaoEncontrada);
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
