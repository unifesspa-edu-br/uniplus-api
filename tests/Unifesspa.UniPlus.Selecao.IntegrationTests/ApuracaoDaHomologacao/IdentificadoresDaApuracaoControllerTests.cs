namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Controllers;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class IdentificadoresDaApuracaoControllerTests
{
    [Fact]
    public async Task Consultar_Pagina_DevolveArrayPuro()
    {
        using ServiceProvider servicos = CriarServicos();
        IdentificadorDaInscricaoDto[] itens = [];
        ApuracaoDaHomologacaoController controller = CriarController(servicos, new(itens, null, null, 7, Guid.NewGuid(), 3, false));
        IActionResult resultado = await ConsultarAsync(controller, false);
        resultado.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(itens);
    }

    [Fact]
    public async Task Consultar_Pagina_EmiteVersaoRegente()
    {
        using ServiceProvider servicos = CriarServicos();
        Guid versao = Guid.NewGuid();
        ApuracaoDaHomologacaoController controller = CriarController(servicos, new([], null, null, 7, versao, 3, false));
        await ConsultarAsync(controller, false);
        controller.Response.Headers["X-Versao-Regente-Id"].ToString().Should().Be(versao.ToString());
    }

    [Fact]
    public async Task Consultar_Pagina_EmiteCicloDoItem()
    {
        using ServiceProvider servicos = CriarServicos();
        ApuracaoDaHomologacaoController controller = CriarController(servicos, new([], null, null, 7, Guid.NewGuid(), 3, false));
        await ConsultarAsync(controller, false);
        controller.Response.Headers["X-Ciclo-Do-Item"].ToString().Should().Be("3");
    }

    [Fact]
    public async Task Consultar_Pagina_ImpedeArmazenamento()
    {
        using ServiceProvider servicos = CriarServicos();
        ApuracaoDaHomologacaoController controller = CriarController(servicos, new([], null, null, 7, Guid.NewGuid(), 3, false));
        await ConsultarAsync(controller, false);
        controller.Response.Headers.CacheControl.ToString().Should().Be("no-store");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consultar_IncluirTotal_ControlaCabecalho(bool incluirTotal)
    {
        using ServiceProvider servicos = CriarServicos();
        ApuracaoDaHomologacaoController controller = CriarController(servicos, new([], null, null, 7, Guid.NewGuid(), 3, false));
        await ConsultarAsync(controller, incluirTotal);
        controller.Response.Headers.ContainsKey("X-Total-Count").Should().Be(incluirTotal);
        if (incluirTotal) controller.Response.Headers["X-Total-Count"].ToString().Should().Be("7");
    }

    [Fact]
    public async Task Consultar_SemLimiteNaPrimeiraPagina_UsaMil()
    {
        using ServiceProvider servicos = CriarServicos();
        IQueryBus bus = Substitute.For<IQueryBus>();
        ApuracaoDaHomologacaoController controller = CriarController(servicos, new([], null, null, 0, Guid.NewGuid(), 1, false), bus);
        await ConsultarAsync(controller, false);
        await bus.Received(1).Send(Arg.Is<ListarIdentificadoresDaApuracaoQuery>(pedido => pedido.Pedido.Pagina.Limit == 1000), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("?limit=")]
    [InlineData("?limit=%20%20")]
    public async Task Consultar_LimiteVazioNaPrimeiraPagina_UsaMil(string consulta)
    {
        using ServiceProvider servicos = CriarServicos();
        IQueryBus bus = Substitute.For<IQueryBus>();
        ApuracaoDaHomologacaoController controller = CriarController(servicos, new([], null, null, 0, Guid.NewGuid(), 1, false), bus);
        controller.Request.QueryString = new QueryString(consulta);
        await ConsultarAsync(controller, false);
        await bus.Received(1).Send(Arg.Is<ListarIdentificadoresDaApuracaoQuery>(pedido => pedido.Pedido.Pagina.Limit == 1000), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_ContinuacaoSemLimite_PreservaLimiteDoCursor()
    {
        using ServiceProvider servicos = CriarServicos();
        IQueryBus bus = Substitute.For<IQueryBus>();
        ApuracaoDaHomologacaoController controller = CriarController(servicos, new([], null, null, 0, Guid.NewGuid(), 1, false), bus);
        await controller.ListarIdentificadores(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PageRequest(Guid.NewGuid(), 20, PaginationDirection.Next, "chave"), new PedidoDaApuracao(), CancellationToken.None);
        await bus.Received(1).Send(Arg.Is<ListarIdentificadoresDaApuracaoQuery>(pedido => pedido.Pedido.Pagina.Limit == 20), Arg.Any<CancellationToken>());
    }

    private static Task<IActionResult> ConsultarAsync(ApuracaoDaHomologacaoController controller, bool incluirTotal) =>
        controller.ListarIdentificadores(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new PageRequest(null, 20, PaginationDirection.Next),
            new PedidoDaApuracao { IncluirTotal = incluirTotal }, CancellationToken.None);

    private static ServiceProvider CriarServicos()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddMvcCore().AddApiExplorer().AddApplicationPart(typeof(ApuracaoDaHomologacaoController).Assembly);
        services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))));
        services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(Substitute.For<IUniPlusEncryptionService>()));
        services.AddCursorPagination(new ConfigurationBuilder().Build());
        return services.BuildServiceProvider();
    }

    private static ApuracaoDaHomologacaoController CriarController(ServiceProvider services, ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto> pagina, IQueryBus? queryBus = null)
    {
        IQueryBus bus = queryBus ?? Substitute.For<IQueryBus>();
        bus.Send(Arg.Any<ListarIdentificadoresDaApuracaoQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>>.Success(pagina));
        ControllerActionDescriptor acao = services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>().Single(a => a.ControllerTypeInfo.AsType() == typeof(ApuracaoDaHomologacaoController) && a.ActionName == "ListarIdentificadores");
        DefaultHttpContext contexto = new() { RequestServices = services };
        contexto.Items[AtoDaBancaNaRequisicao.Chave] = CriarAto();
        return new(bus, Substitute.For<IDomainErrorMapper>()) { ControllerContext = new ControllerContext { HttpContext = contexto, ActionDescriptor = acao } };
    }

    private static AtoAutorizadoDaBanca CriarAto()
    {
        Guid fase = Guid.NewGuid();
        return new(Guid.NewGuid(), new UnidadeDaFase(fase, Guid.NewGuid()), fase, VinculosDaBanca.From(fase, Guid.NewGuid()).Value!);
    }
}
