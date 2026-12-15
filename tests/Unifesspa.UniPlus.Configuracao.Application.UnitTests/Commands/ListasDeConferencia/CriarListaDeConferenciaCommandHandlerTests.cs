namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.ListasDeConferencia;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;

public sealed class CriarListaDeConferenciaCommandHandlerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_CondicoesVaziasOuOmitidas_RecusaSomenteListaVazia(bool vazias)
    {
        CriarListaDeConferenciaCommand comando = new("LISTA", "Lista", null, [new("a", "A", vazias ? [] : null)]);
        Result<Guid> resultado = await CriarListaDeConferenciaCommandHandler.Handle(comando, Substitute.For<IListaDeConferenciaRepository>(), Substitute.For<IDadoCandidatoRepository>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.IsSuccess.Should().Be(!vazias);
        if (vazias) resultado.Errors.Should().ContainSingle(e => e.Field == "itens[0].condicoes" && e.Error == LeituraDasCondicoesDoItem.AlternativasVazias);
    }

    [Theory]
    [InlineData("CODIGO\0INVALIDO")]
    [InlineData("invalido")]
    public async Task Handle_CodigoInvalido_NaoConsultaEAcumulaRecusas(string codigo)
    {
        IListaDeConferenciaRepository repositorio = Substitute.For<IListaDeConferenciaRepository>();
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        CriarListaDeConferenciaCommand comando = new(codigo, "", null, [new("a", "")]);
        Result<Guid> resultado = await CriarListaDeConferenciaCommandHandler.Handle(comando, repositorio, dados, unidade, CancellationToken.None);
        resultado.Errors.Select(e => e.Field).Should().Equal("codigo", "nome", "itens[0].texto");
        await repositorio.DidNotReceiveWithAnyArgs().CodigoExisteAsync(default!, default);
    }
}
