namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Hosting;

using AwesomeAssertions;

using Infrastructure;

using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Selecao.API.Controllers;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>
/// Sentinela contra o TTL de idempotência do endpoint de iniciar o envio
/// divergir do TTL real da URL pre-assinada de
/// PUT. Um <c>[RequiresIdempotencyKey]</c> sem override usa o teto de 24h
/// (ADR-0027) — como a URL expira em <see cref="PrazosDoArquivoEnviado.EnvioSegundos"/>
/// (15 min), um replay depois disso devolveria uma URL inutilizável. O
/// override existe justamente para alinhar os dois; este teste trava que
/// alguém mude uma constante sem a outra.
/// </summary>
public sealed class DocumentoAPublicarIdempotencyTtlSentinelTests : IClassFixture<SelecaoApiFactory>
{
    private readonly SelecaoApiFactory _factory;

    public DocumentoAPublicarIdempotencyTtlSentinelTests(SelecaoApiFactory factory) => _factory = factory;

    [Theory(DisplayName = "IniciarEnvio tem TTL de idempotência igual ao TTL da URL pre-assinada")]
    [InlineData(typeof(DocumentosAPublicarController), nameof(DocumentosAPublicarController.IniciarEnvio))]
    [InlineData(typeof(DocumentosDaFaseAPublicarController), nameof(DocumentosDaFaseAPublicarController.IniciarEnvio))]
    public void IniciarEnvio_TtlIdempotenciaIgualAoTtlDaUrl(Type controller, string acao)
    {
        using HttpClient _ = _factory.CreateClient();
        EndpointDataSource dataSource = _factory.Services.GetRequiredService<EndpointDataSource>();

        RequiresIdempotencyKeyAttribute atributo = ObterIdempotencia(dataSource, controller, acao);

        atributo.Should().NotBeNull();
        atributo.TtlSeconds.Should().Be(
            PrazosDoArquivoEnviado.EnvioSegundos,
            because: "um replay de idempotência depois da URL expirar devolveria uma URL inutilizável");
    }

    [Theory(DisplayName = "ConfirmarEnvio usa o TTL default de idempotência (24h) — resposta não carrega artedado com expiração própria")]
    [InlineData(typeof(DocumentosAPublicarController), nameof(DocumentosAPublicarController.ConfirmarEnvio))]
    [InlineData(typeof(DocumentosDaFaseAPublicarController), nameof(DocumentosDaFaseAPublicarController.ConfirmarEnvio))]
    public void ConfirmarEnvio_UsaTtlDefault(Type controller, string acao)
    {
        using HttpClient _ = _factory.CreateClient();
        EndpointDataSource dataSource = _factory.Services.GetRequiredService<EndpointDataSource>();

        RequiresIdempotencyKeyAttribute atributo = ObterIdempotencia(dataSource, controller, acao);

        atributo.Should().NotBeNull();
        atributo.TtlSeconds.Should().Be(-1, because: "sem override, usa IdempotencyOptions.Ttl");
    }

    private static RequiresIdempotencyKeyAttribute ObterIdempotencia(EndpointDataSource dataSource, Type controller, string acao) =>
        AcoesDosControllers.Obter(dataSource)
            .Where(descriptor => descriptor.ControllerTypeInfo == controller && descriptor.ActionName == acao)
            .Should().ContainSingle(because: "o endpoint deve estar registrado pelo MVC")
            .Subject.EndpointMetadata.OfType<RequiresIdempotencyKeyAttribute>().Single();
}
