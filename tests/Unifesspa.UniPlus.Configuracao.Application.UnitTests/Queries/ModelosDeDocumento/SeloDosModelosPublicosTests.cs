namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries.ModelosDeDocumento;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.API.Controllers;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;

public sealed class SeloDosModelosPublicosTests
{
    [Fact]
    public async Task Listar_MesmaRepresentacao_RevalidaESeloMudaComConteudo()
    {
        IQueryBus bus = Substitute.For<IQueryBus>();
        IReadOnlyList<ModeloPublicoDto> modelos = [new("Modelo", null, "Tipo", "CODIGO", [])];
        bus.Send(Arg.Any<ListarModelosPublicos>(), default).Returns(new ListaPublicaDeModelos(modelos, false));
        ModelosPublicosController controller = Criar(bus);
        (await controller.Listar(null, default)).Should().BeOfType<OkObjectResult>();
        string selo = controller.Response.Headers.ETag.ToString();
        (await controller.Listar(selo, default)).Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(304);
        bus.Send(Arg.Any<ListarModelosPublicos>(), default).Returns(new ListaPublicaDeModelos([new("Modelo", null, "Tipo", "OUTRO_CODIGO", [])], false));
        (await controller.Listar(selo, default)).Should().BeOfType<OkObjectResult>();
        controller.Response.Headers.ETag.ToString().Should().NotBe(selo);
        controller.Response.Headers.CacheControl.ToString().Should().Be("no-cache");
    }

    [Fact]
    public async Task Listar_ComCopiaPendente_IgnoraSeloERetornaNoStoreSemETag()
    {
        IQueryBus bus = Substitute.For<IQueryBus>();
        IReadOnlyList<ModeloPublicoDto> modelos = [new("Modelo", null, "Tipo", "CODIGO", [])];
        bus.Send(Arg.Any<ListarModelosPublicos>(), default).Returns(new ListaPublicaDeModelos(modelos, false));
        ModelosPublicosController controller = Criar(bus);
        await controller.Listar(null, default);
        string selo = controller.Response.Headers.ETag.ToString();
        bus.Send(Arg.Any<ListarModelosPublicos>(), default).Returns(new ListaPublicaDeModelos(modelos, true));

        OkObjectResult resultado = (await controller.Listar(selo, default)).Should().BeOfType<OkObjectResult>().Subject;

        resultado.Value.Should().BeSameAs(modelos);
        controller.Response.Headers.CacheControl.ToString().Should().Be("no-store");
        controller.Response.Headers.ContainsKey("ETag").Should().BeFalse();
    }

    private static ModelosPublicosController Criar(IQueryBus bus) => new(bus, Options.Create(new JsonOptions()))
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
    };
}
