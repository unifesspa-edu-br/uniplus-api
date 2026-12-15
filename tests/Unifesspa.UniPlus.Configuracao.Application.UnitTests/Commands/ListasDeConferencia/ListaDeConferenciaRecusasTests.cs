namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.ListasDeConferencia;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;

public sealed class ListaDeConferenciaRecusasTests
{
    [Fact]
    public async Task Handle_CondicoesRecusadas_NaoDevolveTextoEnviado()
    {
        DadoCandidato opcao = CatalogoDeDadosBuilder.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        opcao.AdicionarValorDominio("A", "A", 0, ativo: true);
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([opcao]);
        CriarListaDeConferenciaCommand comando = new("LISTA", "Lista", null, [new("a", "A", [[
            new("FICTICIO_DESCONHECIDO", "IGUAL", JsonSerializer.SerializeToElement("FICTICIO_UM")),
            new("OPCAO", "MAIOR_IGUAL", JsonSerializer.SerializeToElement(42)),
            new("OPCAO", "IGUAL", JsonSerializer.SerializeToElement("FICTICIO_DOIS"))]])]);
        Result<Guid> resultado = await CriarListaDeConferenciaCommandHandler.Handle(comando, Substitute.For<IListaDeConferenciaRepository>(), dados, Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(e => e.Error.Code).Should().Contain([PredicadoDnfErrorCodes.DadoDesconhecido, PredicadoDnfErrorCodes.OperadorIncompativelComDominio, PredicadoDnfErrorCodes.ValorForaDoDominio]);
        JsonSerializer.Serialize(resultado.Errors).Should().NotContain("FICTICIO");
    }

    [Fact]
    public async Task Handle_ElementosNulos_ContinuaConferindoItens()
    {
        CriarListaDeConferenciaCommand comando = new("LISTA", "Lista", null, [null!, new("a", "A", [null!, [null!]]), new("b", "")]);
        Result<Guid> resultado = await CriarListaDeConferenciaCommandHandler.Handle(comando, Substitute.For<IListaDeConferenciaRepository>(), Substitute.For<IDadoCandidatoRepository>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(e => e.Field).Should().Equal("itens[0]", "itens[1].condicoes[0]", "itens[1].condicoes[1][0]", "itens[2].texto");
    }
}
