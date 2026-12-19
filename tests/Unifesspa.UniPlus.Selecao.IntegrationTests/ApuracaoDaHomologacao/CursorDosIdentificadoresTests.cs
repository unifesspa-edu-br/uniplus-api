namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.API.Controllers;

public sealed class CursorDosIdentificadoresTests
{
    [Theory]
    [InlineData("ListarIdentificadores", 1000, true)]
    [InlineData("ListarIdentificadores", 1001, false)]
    [InlineData("Consultar", 101, false)]
    public async Task Vincular_Limite_RespeitaOMaximoDaRota(string acao, int limite, bool aceito)
    {
        using ServiceProvider servicos = Servicos();
        DefaultModelBindingContext contexto = Contexto(servicos, acao, $"?limit={limite}");
        await new PageRequestModelBinder().BindModelAsync(contexto);
        contexto.Result.IsModelSet.Should().Be(aceito);
        if (aceito) ((PageRequest)contexto.Result.Model!).Limit.Should().Be(limite);
        else CursorPaginationProblemFactory.TryBuild(contexto.ActionContext).Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(422);
    }

    [Theory]
    [InlineData("apuracao-da-homologacao", "ListarIdentificadores")]
    [InlineData("identificadores-da-apuracao-da-homologacao", "Consultar")]
    public async Task Vincular_CursorDaOutraRota_Recusa(string recurso, string acao)
    {
        using ServiceProvider servicos = Servicos();
        CursorPayload payload = new(Guid.NewGuid().ToString(), 20, CursorResourceTag.Compose(recurso, [null, null, null]), new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), PaginationDirection.Next, SortKey: "chave");
        string cursor = await servicos.GetRequiredService<CursorEncoder>().EncodeAsync(payload);
        DefaultModelBindingContext contexto = Contexto(servicos, acao, $"?cursor={Uri.EscapeDataString(cursor)}");
        await new PageRequestModelBinder().BindModelAsync(contexto);
        contexto.Result.IsModelSet.Should().BeFalse();
    }

    private static ServiceProvider Servicos()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AddMvcCore().AddApplicationPart(typeof(ApuracaoDaHomologacaoController).Assembly);
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))));
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(x => x.Arg<byte[]>());
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(x => x.Arg<byte[]>());
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(cifra));
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ProblemType:BaseUri"] = "https://exemplo.invalid/erros/" }).Build();
        servicos.AddDomainErrorMapper(configuracao);
        servicos.AddCursorPagination(configuracao);
        return servicos.BuildServiceProvider();
    }

    private static DefaultModelBindingContext Contexto(ServiceProvider servicos, string acao, string consulta)
    {
        DefaultHttpContext http = new() { RequestServices = servicos };
        http.Request.QueryString = new QueryString(consulta);
        ControllerActionDescriptor descritor = servicos.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>().Single(a => a.ControllerTypeInfo.AsType() == typeof(ApuracaoDaHomologacaoController) && a.ActionName == acao);
        return new DefaultModelBindingContext
        {
            ActionContext = new ActionContext(http, new RouteData(), descritor),
            ModelMetadata = new EmptyModelMetadataProvider().GetMetadataForType(typeof(PageRequest)),
            ModelName = "page",
            ModelState = new ModelStateDictionary()
        };
    }
}
