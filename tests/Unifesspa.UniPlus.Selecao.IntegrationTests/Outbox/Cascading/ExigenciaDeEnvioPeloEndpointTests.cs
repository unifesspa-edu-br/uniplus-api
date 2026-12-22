namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static ApoioDoCronogramaDeFasesPeloEndpoint;

/// <summary>A gravação pela tela guarda, devolve e retira a exigência em que o arquivo é enviado.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ExigenciaDeEnvioPeloEndpointTests(CascadingFixture ambienteDeTeste)
{
    private const string Campo = "exigenciaDeEnvioChave";

    [Fact]
    public async Task Gravar_VinculoDeEnvio_GuardaDevolveERetira()
    {
        Cenario cenario = await SemearAsync();
        string geral = await GravarAExigenciaDeEnvioAsync(cenario, cenario.FaseDeResultado, "HABILITACAO");

        await GravarComSucessoAsync(cenario, Regra(cenario, cenario.FaseDeResultado, "HABILITACAO", geral), Regra(cenario, cenario.FaseDeResultado, "HABILITACAO", envio: geral));

        DocumentoExigido dependente = (await LerAsync(cenario.ProcessoId)).Single(item => item.Chave.Valor != geral);
        dependente.ExigenciaDeEnvioChave!.Value.Valor.Should().Be(geral);
        (await LerPelaApiAsync(cenario)).Should().BeEquivalentTo(new (string, string?)[] { (geral, null), (dependente.Chave.Valor, geral) });

        await GravarComSucessoAsync(cenario, Regra(cenario, cenario.FaseDeResultado, "HABILITACAO", geral), Regra(cenario, cenario.FaseDeResultado, "HABILITACAO", dependente.Chave.Valor));

        (await LerAsync(cenario.ProcessoId)).Should().OnlyContain(item => item.ExigenciaDeEnvioChave == null);
    }

    [Fact]
    public async Task Gravar_VinculoNaFaseDeInscricao_RecusaSemGravar()
    {
        Cenario cenario = await SemearAsync();
        string geral = await GravarAExigenciaDeEnvioAsync(cenario, cenario.FaseDeInscricao, "INSCRICAO");

        using HttpResponseMessage resposta = await GravarAsync(
            cenario, Regra(cenario, cenario.FaseDeInscricao, "INSCRICAO", geral), Regra(cenario, cenario.FaseDeInscricao, "INSCRICAO", envio: geral));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        JsonNode.Parse(corpo)!["code"]!.GetValue<string>().Should().Be("uniplus.selecao.documento_exigido.exigencia_de_envio_na_inscricao");
        (await LerAsync(cenario.ProcessoId)).Should().ContainSingle();
    }

    private async Task<string> GravarAExigenciaDeEnvioAsync(Cenario cenario, Guid fase, string formulario)
    {
        await GravarComSucessoAsync(cenario, Regra(cenario, fase, formulario));
        return (await LerAsync(cenario.ProcessoId)).Single().Chave.Valor;
    }

    private static JsonObject Regra(Cenario cenario, Guid fase, string formulario, string? chave = null, string? envio = null)
    {
        JsonObject documento = Documento(cenario.TipoDeDocumentoId, fase, formulario);
        Declarar(documento, "chave", chave);
        Declarar(documento, Campo, envio);
        return new JsonObject { ["forma"] = "DOCUMENTO", ["documento"] = documento };
    }

    private static JsonObject Documento(Guid tipo, Guid fase, string formulario) => new()
    {
        ["tipoDocumento"] = new JsonObject { ["id"] = tipo.ToString() },
        ["momento"] = new JsonObject { ["faseId"] = fase.ToString(), ["formularioCodigo"] = formulario },
        ["aplicabilidade"] = new JsonObject { ["tipo"] = "GERAL" },
        ["indeferimento"] = new JsonObject { ["obrigatorio"] = true },
        ["requisitos"] = new JsonObject { ["formatosPermitidos"] = "QUALQUER" },
    };

    // O campo sem valor fica fora do pedido: a gravação trata a omissão como retirada.
    private static void Declarar(JsonObject documento, string campo, string? valor)
    {
        if (valor is not null)
        {
            documento[campo] = valor;
        }
    }

    private async Task<Cenario> SemearAsync()
    {
        CatalogosDoEnvelopeFechado.CatalogosSemeados catalogos = await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(
            ambienteDeTeste.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        await using AsyncServiceScope escopo = ambienteDeTeste.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(contexto,
            new OpcoesDoProcessoSeletivoPublicavel { Nome = "Processo com envio único", ComDadosDaInscricao = true });
        return new(
            ambienteDeTeste.Factory.CreateClient(), processo.Id, catalogos.TipoDocumentoId,
            processo.CronogramaFases.Single(static fase => !fase.ColetaInscricao).Id,
            processo.CronogramaFases.Single(static fase => fase.ColetaInscricao).Id);
    }

    private static async Task GravarComSucessoAsync(Cenario cenario, params JsonNode[] regras)
    {
        using HttpResponseMessage resposta = await GravarAsync(cenario, regras);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> GravarAsync(Cenario cenario, params JsonNode[] regras)
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Put, new Uri($"/api/selecao/processos-seletivos/{cenario.ProcessoId}/documentos-exigidos", UriKind.Relative))
        { Content = JsonContent.Create(new JsonArray(regras)) };
        Autenticar(requisicao);
        requisicao.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await cenario.Cliente.SendAsync(requisicao);
    }

    private static async Task<(string, string?)[]> LerPelaApiAsync(Cenario cenario)
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{cenario.ProcessoId}", UriKind.Relative));
        Autenticar(requisicao);
        using HttpResponseMessage resposta = await cenario.Cliente.SendAsync(requisicao);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonNode processo = (await resposta.Content.ReadFromJsonAsync<JsonNode>())!;
        return [.. processo["documentosExigidos"]!.AsArray().Select(static item => (item!["chave"]!.GetValue<string>(), item[Campo]?.GetValue<string>()))];
    }

    private async Task<List<DocumentoExigido>> LerAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = ambienteDeTeste.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await contexto.Set<DocumentoExigido>().Where(item => item.ProcessoSeletivoId == processo).ToListAsync();
    }

    private sealed record Cenario(HttpClient Cliente, Guid ProcessoId, Guid TipoDeDocumentoId, Guid FaseDeResultado, Guid FaseDeInscricao);
}
