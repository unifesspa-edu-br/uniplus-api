namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.ListasDeConferencia;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;

public sealed class ListaDeConferenciaVinculosTests
{
    [Theory]
    [InlineData("\"\\ud800\"", "IGUAL")]
    [InlineData("[\"\\udc00\"]", "ALGUM_DE")]
    public async Task Handle_UnicodeInvalido_RecusaValorEContinua(string json, string operador)
    {
        using JsonDocument documento = JsonDocument.Parse(json);
        DadoCandidato dado = PrepararDado("protecao");
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([dado]);
        ItemDaListaDeclarado[] itens = [new("a", "A", [[new("OPCAO", operador, documento.RootElement)]]), new("b", "")];
        Result<Guid> resultado = await CriarListaDeConferenciaCommandHandler.Handle(new("LISTA", "Lista", null, itens), Substitute.For<IListaDeConferenciaRepository>(), dados, Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Should().Contain(e => e.Field == "itens[0].condicoes[0][0].valor" && e.Error.Code == ListaDeConferenciaErrorCodes.TextoNaoGravavel);
        resultado.Errors.Should().Contain(e => e.Field == "itens[1].texto");
        resultado.Errors.Should().Contain(e => e.Error.Code == VinculoCatalogoErrorCodes.DadoComProtecaoPendente);
    }

    [Theory]
    [InlineData("dado", VinculoCatalogoErrorCodes.DadoDesativado)]
    [InlineData("protecao", VinculoCatalogoErrorCodes.DadoComProtecaoPendente)]
    [InlineData("valor", VinculoCatalogoErrorCodes.ValorDesativado)]
    public async Task Handle_VinculoIndisponivel_RecusaNovoEPreservaExistente(string situacao, string codigo)
    {
        ItemDaListaDeclarado[] itens = [new("a", "A", [[new("OPCAO", "IGUAL", JsonSerializer.SerializeToElement("A"))]])];
        ListaDeConferencia lista = ListaDeConferencia.Criar("LISTA", "Lista", null, itens).Value!;
        DadoCandidato dado = PrepararDado(situacao);
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([dado]);
        IListaDeConferenciaRepository repositorio = Substitute.For<IListaDeConferenciaRepository>();
        repositorio.ObterPorIdAsync(lista.Id, Arg.Any<CancellationToken>()).Returns(lista);
        Result<Guid> criacao = await CriarListaDeConferenciaCommandHandler.Handle(new("NOVA", "Lista", null, itens), repositorio, dados, Substitute.For<IUnitOfWork>(), CancellationToken.None);
        Result alteracao = await AtualizarListaDeConferenciaCommandHandler.Handle(new(lista.Id, "Alterada", null, itens), repositorio, dados, Substitute.For<IUnitOfWork>(), CancellationToken.None);
        criacao.Errors.Should().Contain(e => e.Error.Code == codigo && e.Field == "itens[0].condicoes[0][0].codigoDoDado");
        alteracao.IsSuccess.Should().BeTrue(alteracao.Error?.Message);
    }

    private static DadoCandidato PrepararDado(string situacao)
    {
        DadoCandidato dado = CatalogoDeDadosBuilder.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        dado.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        if (situacao != "protecao") Aprovar(dado);
        if (situacao == "dado") dado.Desativar().IsSuccess.Should().BeTrue();
        if (situacao == "valor") dado.DesativarValor("A").IsSuccess.Should().BeTrue();
        return dado;
    }

    private static void Aprovar(DadoCandidato dado)
    {
        dado.SolicitarAprovacaoDaProtecao("ator.ficticio.um", DateTimeOffset.UnixEpoch).IsSuccess.Should().BeTrue();
        dado.AprovarProtecao("ator.ficticio.dois", DateTimeOffset.UnixEpoch).IsSuccess.Should().BeTrue();
    }
}
