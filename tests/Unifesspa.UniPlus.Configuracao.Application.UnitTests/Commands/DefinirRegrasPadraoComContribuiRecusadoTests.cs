namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Predicados;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class DefinirRegrasPadraoComContribuiRecusadoTests
{
    [Fact]
    public async Task Definir_ContribuicaoRecusada_ConfereTodasAsCondicoes()
    {
        DadoCandidato opcao = Opcao();
        DadoCandidato inativo = CatalogoDeDadosBuilder.Declarado("INATIVO");
        inativo.Desativar().IsSuccess.Should().BeTrue();
        Result resultado = await Definir([opcao, inativo],
            [new(" ", [[Condicao("OPCAO", "FORA"), Condicao("INATIVO", true)]]),
             new(null, [[Condicao("OPCAO", "FORA")]])]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[0]", RegraDerivacaoErrorCodes.ContribuiObrigatorio),
            ("regras[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("regras[1].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("regras[0]", DadoCandidatoErrorCodes.RegraCitaDadoDesativado));
    }

    [Fact]
    public async Task Definir_CondicaoMalformada_ConfereOutraCondicaoNaPosicaoOriginal()
    {
        Result resultado = await Definir([Opcao()], [new(null, [[Condicao("", true), Condicao("OPCAO", "FORA")]])]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[0].quando[0][0].dado", "CondicaoDnf.DadoObrigatorio"),
            ("regras[0].quando[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public async Task Definir_DadoNaoCitavel_ConfereOutraCondicaoNaPosicaoOriginal()
    {
        DadoCandidato texto = DadosCandidatoDeTeste.Declarado(TipoDoDado.Texto);
        Result resultado = await Definir([texto, Opcao()],
            [new(null, [[Condicao(DadosCandidatoDeTeste.Codigo, "A"), Condicao("OPCAO", "FORA")]]), new(" ", [])]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[1]", RegraDerivacaoErrorCodes.ContribuiObrigatorio),
            ("regras[0]", DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel),
            ("regras[0].quando[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public async Task Definir_RegraNula_PreservaAPosicaoDaRegraSeguinte()
    {
        Result resultado = await Definir([Opcao()], [null!, new(null, [[Condicao("OPCAO", "FORA")]])]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[0]", DadoCandidatoErrorCodes.RegraPadraoMalformada),
            ("regras[1].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public async Task Definir_DadoAusente_ConfereOCorpoCompleto()
    {
        Result resultado = await DefinirPara(null, CorpoCompleto());
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            [.. RecusasDoCorpo(), (null, DadoCandidatoErrorCodes.NaoEncontrado)]);
    }

    [Fact]
    public async Task Definir_DadoDeSistema_AcumulaRecusaDeEstadoAoFinal()
    {
        DadoCandidato dado = CriacaoDoDado.Criar(new("SISTEMA", "Sistema", "Descrição."), OrigemDado.Declarado,
            "CAMPO_FORMULARIO:SISTEMA", CatalogoDeDadosBuilder.Definicao(TipoDoDado.SimOuNao), sistema: true).Value!;
        Result resultado = await DefinirPara(dado, CorpoCompleto());
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            [.. RecusasDoCorpo(), (null, DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada)]);
    }

    [Fact]
    public async Task Definir_DadoNaoDerivado_AcumulaRecusaDeEstadoAoFinal()
    {
        DadoCandidato dado = CatalogoDeDadosBuilder.Declarado("DECLARADO");
        Result resultado = await DefinirPara(dado, [new(null, [[Condicao("OPCAO", "FORA")]])]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            (null, DadoCandidatoErrorCodes.RegrasPadraoSoEmDerivadoPorRegra));
    }

    [Fact]
    public async Task Definir_DadoNaoDerivadoSemOutrosErros_PreservaRecusaDeEstado()
    {
        Result resultado = await DefinirPara(CatalogoDeDadosBuilder.Declarado("DECLARADO"), []);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, DadoCandidatoErrorCodes.RegrasPadraoSoEmDerivadoPorRegra));
    }

    [Fact]
    public async Task Definir_Derivado_ConfereOCorpoCompleto()
    {
        DadoCandidato derivado = CriacaoDoDado.CriarDerivadoDoAdministrador(
            new("DERIVADO", "Derivado", "Descrição."), CatalogoDeDadosBuilder.Definicao(TipoDoDado.SimOuNao)).Value!;
        Result resultado = await DefinirPara(derivado, CorpoCompleto());
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(RecusasDoCorpo());
    }

    private static RegraPadraoInput[] CorpoCompleto() =>
        [new(null, [[new("OPCAO", "INVALIDO", JsonSerializer.SerializeToElement("A")),
            Condicao(DadosCandidatoDeTeste.Codigo, "A"), Condicao("OPCAO", "FORA")]]), new(" ", [])];

    private static (string?, string)[] RecusasDoCorpo() =>
        [("regras[0].quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
         ("regras[1]", RegraDerivacaoErrorCodes.ContribuiObrigatorio),
         ("regras[0]", DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel),
         ("regras[0].quando[0][2].valor", PredicadoDnfErrorCodes.ValorForaDoDominio)];

    private static async Task<Result> DefinirPara(DadoCandidato? dado, RegraPadraoInput[] regras)
    {
        Guid id = dado?.Id ?? Guid.NewGuid();
        IDadoCandidatoRepository repositorio = Substitute.For<IDadoCandidatoRepository>();
        repositorio.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns(dado);
        repositorio.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(
            [Opcao(), DadosCandidatoDeTeste.Declarado(TipoDoDado.Texto)]);
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        Result resultado = await DefinirRegrasPadraoCommandHandler.Handle(new(id, regras), repositorio,
            Substitute.For<IPrecedenciaFaseRepository>(), unidade, CancellationToken.None);
        await unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        return resultado;
    }

    private static CondicaoDoPredicadoInput Condicao(string dado, object valor) =>
        new(dado, "IGUAL", JsonSerializer.SerializeToElement(valor));

    private static DadoCandidato Opcao()
    {
        DadoCandidato dado = CatalogoDeDadosBuilder.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        dado.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        return dado;
    }

    private static async Task<Result> Definir(DadoCandidato[] dados, RegraPadraoInput[] regras)
    {
        DadoCandidato derivado = CriacaoDoDado.CriarDerivadoDoAdministrador(
            new("DERIVADO", "Derivado", "Descrição do dado."), CatalogoDeDadosBuilder.Definicao(TipoDoDado.SimOuNao)).Value!;
        IDadoCandidatoRepository repositorio = Substitute.For<IDadoCandidatoRepository>();
        repositorio.ObterPorIdAsync(derivado.Id, Arg.Any<CancellationToken>()).Returns(derivado);
        repositorio.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([.. dados, derivado]);
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        Result resultado = await DefinirRegrasPadraoCommandHandler.Handle(new(derivado.Id, regras), repositorio,
            Substitute.For<IPrecedenciaFaseRepository>(), unidade, CancellationToken.None);
        await unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        derivado.RegrasPadrao.Should().BeEmpty();
        return resultado;
    }
}
