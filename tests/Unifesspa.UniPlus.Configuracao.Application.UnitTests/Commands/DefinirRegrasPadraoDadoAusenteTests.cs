namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;

public sealed class DefinirRegrasPadraoDadoAusenteTests
{
    [Fact]
    public async Task Definir_AusenteComValorForaDoDominio_AcumulaNaoEncontrado()
    {
        DadoCandidato opcao = CatalogoDeDadosBuilder.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        opcao.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        IDadoCandidatoRepository repositorio = Substitute.For<IDadoCandidatoRepository>();
        repositorio.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([opcao]);
        var regras = new RegraPadraoInput[] { new(null, [[new("OPCAO", "IGUAL", JsonSerializer.SerializeToElement("FORA"))]]) };
        Result resultado = await DefinirRegrasPadraoCommandHandler.Handle(new(Guid.NewGuid(), regras), repositorio,
            Substitute.For<IPrecedenciaFaseRepository>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            (null, DadoCandidatoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Definir_AusenteComPedidoValido_RetornaSomenteNaoEncontrado()
    {
        Result resultado = await DefinirRegrasPadraoCommandHandler.Handle(new(Guid.NewGuid(), []),
            Substitute.For<IDadoCandidatoRepository>(), Substitute.For<IPrecedenciaFaseRepository>(),
            Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((null, DadoCandidatoErrorCodes.NaoEncontrado));
        resultado.Error!.Message.Should().Be("Dado do candidato não encontrado.");
    }

    [Fact]
    public async Task Definir_AusenteComFormaRecusada_AcumulaNaoEncontrado()
    {
        Result resultado = await DefinirRegrasPadraoCommandHandler.Handle(new(Guid.NewGuid(), [new(" ", [])]),
            Substitute.For<IDadoCandidatoRepository>(), Substitute.For<IPrecedenciaFaseRepository>(),
            Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[0]", "RegraDerivacao.ContribuiObrigatorio"), (null, DadoCandidatoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Definir_AusenteComCorpoCompleto_AcumulaTodasAsRecusas()
    {
        DadoCandidato opcao = CatalogoDeDadosBuilder.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        opcao.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        IDadoCandidatoRepository repositorio = Substitute.For<IDadoCandidatoRepository>();
        repositorio.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([opcao, DadosCandidatoDeTeste.Declarado(TipoDoDado.Texto)]);
        Result resultado = await DefinirRegrasPadraoCommandHandler.Handle(new(Guid.NewGuid(), CorpoCompleto()), repositorio,
            Substitute.For<IPrecedenciaFaseRepository>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[0].quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("regras[1]", "RegraDerivacao.ContribuiObrigatorio"), ("regras[0]", DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel),
            ("regras[0].quando[0][2].valor", PredicadoDnfErrorCodes.ValorForaDoDominio), (null, DadoCandidatoErrorCodes.NaoEncontrado));
    }

    private static RegraPadraoInput[] CorpoCompleto() =>
        [new(null, [[new("OPCAO", "INVALIDO", JsonSerializer.SerializeToElement("A")),
            new(DadosCandidatoDeTeste.Codigo, "IGUAL", JsonSerializer.SerializeToElement("A")),
            new("OPCAO", "IGUAL", JsonSerializer.SerializeToElement("FORA"))]]), new(" ", [])];
}
