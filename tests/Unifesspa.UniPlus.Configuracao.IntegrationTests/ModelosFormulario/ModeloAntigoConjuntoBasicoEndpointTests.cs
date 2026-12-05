namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModeloFormularioHttp;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ModeloAntigoConjuntoBasicoEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    [Fact]
    public async Task ModeloAntigo_LeituraERegravacao_UsamConjuntoAtual()
    {
        ModeloFormulario modelo = ModeloAntigo();
        await InserirAsync(modelo);
        using HttpClient client = fixture.Factory.CreateClient();
        JsonObject lido = await ObterAsync(client, modelo.Id);
        JsonNode conteudo = ParaEscrita(lido["conteudo"]!);
        Textos(conteudo["itens"]!, "dadoCodigo").Should().Contain(ConjuntoBasicoDaInscricao.Dados).And.NotContain("DOCUMENTO_IDENTIFICACAO_NUMERO");
        await RegravarAsync(client, modelo.Id, lido["descritivo"]!, conteudo);
        JsonNode semBasicos = conteudo.DeepClone();
        semBasicos["itens"] = new JsonArray();
        semBasicos["paginas"]!.AsArray().Remove(semBasicos["paginas"]!.AsArray().Single(p => p!["codigo"]!.GetValue<string>() == ConjuntoBasicoDaInscricao.CodigoDaSecao));
        await RegravarAsync(client, modelo.Id, lido["descritivo"]!, semBasicos);
    }

    private async Task InserirAsync(ModeloFormulario modelo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.ModelosFormulario.Add(modelo);
        await db.SaveChangesAsync();
    }

    private static async Task RegravarAsync(HttpClient client, Guid id, JsonNode descritivo, JsonNode conteudo)
    {
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{id}", new { descritivo = descritivo.DeepClone(), conteudo });
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static ModeloFormulario ModeloAntigo()
    {
        PaginaDoModelo basicos = new(ConjuntoBasicoDaInscricao.CodigoDaSecao, 0, TipoPaginaFormulario.Secao, null, "Dados antigos", null, null, null);
        PaginaDoModelo revisao = new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null);
        ItemDoModelo nome = new("NOME", 1, basicos.Codigo, new ApresentacaoDoCampo("Nome antigo", TipoDeCampo.Texto), "LIVRE", new RegrasDoCampo(null, Obrigatoriedade.Sempre, []));
        ItemDoModelo retirado = new("DOCUMENTO_IDENTIFICACAO_NUMERO", 2, basicos.Codigo, new ApresentacaoDoCampo("Documento", TipoDeCampo.Texto), "LIVRE", new RegrasDoCampo(null, Obrigatoriedade.Sempre, []));
        Result<ModeloFormulario> modelo = ModeloFormulario.Criar(CodigoUnico(), new("Modelo antigo", null, null), DeclaracaoDoFormulario.DaInscricao,
            new ConteudoDoModelo("Inscrição", [basicos, revisao], [nome, retirado], [], [], []), new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal));
        modelo.IsSuccess.Should().BeTrue(string.Join("; ", modelo.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        return modelo.Value!;
    }
}
