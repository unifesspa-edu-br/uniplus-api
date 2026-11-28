namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

using static ApoioDoCronogramaDeFasesPeloEndpoint;

/// <summary>
/// A exigência de documento que cita um modelo, pelo HTTP: o modelo citado sem o identificador, ausente ou nulo, é
/// recusado com 422 como campo obrigatório, junto das demais recusas da exigência; o identificador informado que o
/// processo não tem continua recusado como modelo não encontrado.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class ModeloCitadoNaExigenciaEndpointTests(CascadingFixture ambienteDeTeste)
{
    private const string CampoDoModelo = "regrasDeComprovacao[0].documento.requisitos.modelo.modeloId";

    [Theory(DisplayName = "Modelo citado sem o identificador, omitido ou nulo, é recusado com 422 como campo obrigatório")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ModeloSemId_422_Obrigatorio(bool comNulo)
    {
        HttpResponseMessage resposta = await GravarAsync(modelo => ComIdOmitidoOuNulo(modelo, comNulo));

        using (resposta)
        {
            await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, CampoDoModelo);
        }
    }

    [Fact(DisplayName = "Modelo citado sem o identificador e sem os formatos devolve as duas recusas juntas")]
    public async Task ModeloSemIdESemFormatos_422_AsDuasRecusas()
    {
        HttpResponseMessage resposta = await GravarAsync(modelo => ComIdOmitidoOuNulo(modelo, comNulo: false), semFormatos: true);

        using (resposta)
        {
            await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
                resposta,
                ("regrasDeComprovacao[0].documento.requisitos.formatosPermitidos", "uniplus.selecao.formatos_permitidos.obrigatorio"),
                (CampoDoModelo, RecusaDeCampoObrigatorioNoDominio.Code));
        }
    }

    [Fact(DisplayName = "Modelo informado que o processo não tem continua recusado como não encontrado, no campo do modelo")]
    public async Task ModeloInformadoInexistente_422_NaoEncontrado()
    {
        HttpResponseMessage resposta = await GravarAsync(modelo => modelo["modeloId"] = Guid.CreateVersion7().ToString());

        using (resposta)
        {
            await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
                resposta, (CampoDoModelo, "uniplus.selecao.documento_exigido.modelo_nao_encontrado"));
        }
    }

    private static void ComIdOmitidoOuNulo(JsonObject modelo, bool comNulo)
    {
        if (comNulo)
        {
            modelo["modeloId"] = null;
        }
    }

    private async Task<HttpResponseMessage> GravarAsync(Action<JsonObject> citarModelo, bool semFormatos = false)
    {
        CatalogosDoEnvelopeFechado.CatalogosSemeados catalogos = await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(
            ambienteDeTeste.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        (Guid processo, Guid fase) = await CriarProcessoAsync();
        JsonObject modelo = [];
        citarModelo(modelo);
        JsonArray pedido = PedidoComModelo(catalogos.TipoDocumentoId, fase, modelo, semFormatos);
        using HttpClient cliente = ambienteDeTeste.Factory.CreateClient();
        using HttpRequestMessage requisicao = new(HttpMethod.Put, new Uri($"/api/selecao/processos-seletivos/{processo}/documentos-exigidos", UriKind.Relative))
        { Content = JsonContent.Create(pedido) };
        Autenticar(requisicao);
        requisicao.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await cliente.SendAsync(requisicao);
    }

    private async Task<(Guid, Guid)> CriarProcessoAsync()
    {
        await using AsyncServiceScope escopo = ambienteDeTeste.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (Domain.Entities.ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(contexto,
            new OpcoesDoProcessoSeletivoPublicavel { Nome = "Processo de exigências com modelo" });
        return (processo.Id, processo.CronogramaFases.First().Id);
    }

    private static JsonArray PedidoComModelo(Guid tipo, Guid fase, JsonObject modelo, bool semFormatos) =>
    [
        new JsonObject
        {
            ["forma"] = "DOCUMENTO",
            ["documento"] = DocumentoExigido(tipo, fase, RequisitosComModelo(modelo, semFormatos)),
        },
    ];

    private static JsonObject DocumentoExigido(Guid tipo, Guid fase, JsonObject requisitos) => new()
    {
        ["tipoDocumento"] = new JsonObject { ["id"] = tipo.ToString() },
        ["momento"] = new JsonObject { ["faseId"] = fase.ToString(), ["formularioCodigo"] = "INSCRICAO" },
        ["aplicabilidade"] = new JsonObject { ["tipo"] = "GERAL" },
        ["indeferimento"] = new JsonObject { ["obrigatorio"] = true, ["abrePrazoParaReenvio"] = false },
        ["requisitos"] = requisitos,
    };

    private static JsonObject RequisitosComModelo(JsonObject modelo, bool semFormatos)
    {
        JsonObject requisitos = new() { ["modelo"] = modelo };
        if (!semFormatos)
        {
            requisitos["formatosPermitidos"] = "QUALQUER";
        }

        return requisitos;
    }
}
