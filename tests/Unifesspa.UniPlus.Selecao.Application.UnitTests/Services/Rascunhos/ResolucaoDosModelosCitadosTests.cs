namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ResolucaoDosModelosCitadosTests
{
    private readonly FakeTimeProvider _relogio = new();
    private readonly IModeloDeDocumentoRepository _modelos = Substitute.For<IModeloDeDocumentoRepository>();

    [Fact]
    public async Task Resolver_CitacoesResolvidasERecusadas_ResolveSoOConfirmadoNasPosicoesOriginais()
    {
        Guid dono = Guid.CreateVersion7();
        ModeloDeDocumento confirmado = ModeloDeDocumento.IniciarPendente(dono, "Modelo", "ODT", _relogio, TimeSpan.FromMinutes(15)).Value!;
        confirmado.Confirmar(1024, new string('a', 64), _relogio).IsSuccess.Should().BeTrue();
        ModeloDeDocumento pendente = ModeloDeDocumento.IniciarPendente(dono, "Pendente", "ODT", _relogio, TimeSpan.FromMinutes(15)).Value!;
        _modelos.ListarDoProcessoAsync(dono, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([confirmado, pendente]);
        JsonObject documento = Documento(Guid.CreateVersion7(), confirmado.Id, pendente.Id, confirmado.Id);
        ResultadoDosModelosCitados resultado = await new ResolucaoDosModelosCitados(_modelos).ResolverAsync(dono, documento, CancellationToken.None);

        resultado.Modelos.Keys.Should().Equal(1, 3);
        resultado.Modelos.Values.Select(modelo => modelo.ModeloId).Should().Equal(confirmado.Id, confirmado.Id);
    }

    [Fact]
    public async Task Resolver_SemCitacoes_NaoConsultaModelos()
    {
        ResultadoDosModelosCitados resultado = await new ResolucaoDosModelosCitados(_modelos).ResolverAsync(Guid.CreateVersion7(), new JsonObject(), CancellationToken.None);
        resultado.Modelos.Should().BeEmpty();
        await _modelos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default!, default);
    }

    private static JsonObject Documento(params Guid[] identificadores) => new()
    {
        ["documentosExigidos"] = new JsonObject
        {
            ["exigencias"] = new JsonArray(identificadores.Select(id => (JsonNode)new JsonObject { ["modeloId"] = id.ToString() }).ToArray()),
        },
    };
}
