namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class CadastroDoProcessoEquivalenciaEndpointTests(CascadingFixture fixture)
{
    private const string Conta = "conta_ficticia_equivalencia";

    [Fact(DisplayName = "Publicar sem recurso da homologação recusa a configuração")]
    public async Task Publicar_SemCicloDeRecurso_RecusaComOsCodigosDaHomologacao()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture, comCicloDeRecurso: false);
        await cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(Conta);
        using HttpResponseMessage resposta = await cenario.PublicarAsync(Conta, rascunho);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, conteudo);
        ConferirRecusaDaHomologacao(JsonNode.Parse(conteudo)!, rascunho.Documento);
    }

    private static void ConferirRecusaDaHomologacao(JsonNode resposta, JsonObject documento)
    {
        const string prefixo = "uniplus.selecao.homologacao_das_inscricoes.";
        JsonArray fases = documento["cronograma"]!["fases"]!.AsArray();
        int indice = fases.ToList().FindIndex(f => f!["regraDeHomologacao"] is not null);
        indice.Should().BeGreaterThanOrEqualTo(0);
        resposta["code"]!.ToString().Should().Be(prefixo + "resultado_preliminar_ausente");
        resposta["detail"]!.ToString().Should().Be("A fase 'Resultado final' homologa as inscrições e precisa publicar o resultado preliminar do ato 'RESULTADO_CLASSIFICACAO'.");
        JsonArray erros = resposta["errors"]!.AsArray();
        erros.Should().Contain(e => e!["code"]!.ToString() == prefixo + "resultado_preliminar_ausente" && e["field"]!.ToString() == $"/cronograma/fases/{indice}/publicacoesPrevistas");
        erros.Should().Contain(e => e!["code"]!.ToString() == prefixo + "regra_de_recurso_ausente" && e["field"]!.ToString() == $"/cronograma/fases/{indice}/regraRecurso");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Publicar_AposCadastroOuDiretamente_CongelaMesmaConfiguracao(bool comMotivo)
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture, comCicloDeRecurso: true);
        await cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        string? codigo = comMotivo ? await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services) : null;
        RascunhoPronto direto = await CriarDiretoAsync(cenario, codigo);
        RascunhoPronto cadastrado = await cenario.CriarRascunhoCompletoAsync(Conta, documento => CopiarDocumento(direto.Documento, documento));
        await CadastrarEPublicarAsync(cenario, cadastrado);
        using HttpResponseMessage resposta = await cenario.PublicarAsync(Conta, direto);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        JsonObject primeira = await CongeladaAsync(direto.Id);
        JsonObject segunda = await CongeladaAsync(cadastrado.Id);
        if (codigo is not null)
            primeira["motivosDeDecisao"]!.AsArray().Should().ContainSingle(motivo => motivo!["codigo"]!.GetValue<string>() == codigo);
        Comparar(primeira, segunda, direto, cadastrado);
    }

    private static Task<RascunhoPronto> CriarDiretoAsync(CenarioDaPublicacaoDoRascunho cenario, string? codigo) =>
        cenario.CriarRascunhoCompletoAsync(Conta, documento =>
        {
            if (codigo is not null)
            {
                MotivoDoCadastroDeTeste.IncluirParaPublicacao(documento, codigo);
                IncluirProcedimentoDaAnalise(documento);
            }
        });

    private static void IncluirProcedimentoDaAnalise(JsonObject documento)
    {
        JsonNode fase = documento["cronograma"]!["fases"]!.AsArray().Single(f => f!["regraDeHomologacao"] is not null)!;
        JsonArray procedimentos = fase["regraRecurso"]!["procedimentosDeRecurso"]!.AsArray();
        JsonNode procedimento = procedimentos[0]!.DeepClone();
        procedimento["tipoDeDecisao"] = "ANALISE_DOCUMENTAL";
        procedimentos.Add(procedimento);
    }

    private static void CopiarDocumento(JsonObject origem, JsonObject destino)
    {
        string identificador = destino["identificacao"]!["identificadorLegivel"]!.GetValue<string>();
        destino.Clear();
        foreach ((string chave, JsonNode? valor) in origem)
            destino[chave] = valor?.DeepClone();
        destino["identificacao"]!["identificadorLegivel"] = identificador;
        identificador.Should().NotBe(origem["identificacao"]!["identificadorLegivel"]!.GetValue<string>());
    }

    private static async Task CadastrarEPublicarAsync(CenarioDaPublicacaoDoRascunho cenario, RascunhoPronto rascunho)
    {
        using HttpResponseMessage cadastro = await cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"{Rota}/{rascunho.Id}/cadastro", ifMatch: "\"1\"", chave: Guid.CreateVersion7().ToString());
        cadastro.StatusCode.Should().Be(HttpStatusCode.Created, await cadastro.Content.ReadAsStringAsync());
        using HttpResponseMessage leitura = await cenario.Cliente.EnviarAsync(Conta, HttpMethod.Get, $"/api/selecao/processos-seletivos/{rascunho.Id}");
        leitura.StatusCode.Should().Be(HttpStatusCode.OK, await leitura.Content.ReadAsStringAsync());
        using HttpResponseMessage publicacao = await cenario.Cliente.EnviarAsync(Conta, HttpMethod.Post, $"/api/selecao/processos-seletivos/{rascunho.Id}/publicacao", CorpoDaPublicacao(rascunho.DocumentoDoEditalId), chave: Guid.CreateVersion7().ToString());
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
    }

    private async Task<JsonObject> CongeladaAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string json = await banco.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processo && v.NumeroVersao == 1)
            .Select(v => v.ConfiguracaoCongelada).SingleAsync();
        return JsonNode.Parse(json)!.AsObject();
    }

    private static void Comparar(JsonObject primeira, JsonObject segunda, RascunhoPronto direto, RascunhoPronto cadastrado)
    {
        Dictionary<string, string> identificadores = new(StringComparer.Ordinal)
        {
            [cadastrado.Id.ToString()] = direto.Id.ToString(),
            [cadastrado.DocumentoDoEditalId.ToString()] = direto.DocumentoDoEditalId.ToString(),
        };
        primeira["identificadorLegivel"]!.ToString().Should().NotBe(segunda["identificadorLegivel"]!.ToString());
        segunda["identificadorLegivel"] = primeira["identificadorLegivel"]!.DeepClone();
        AssociarIdentificadores(primeira, segunda, identificadores);
        SubstituirIdentificadores(segunda, identificadores);
        JsonNode.DeepEquals(primeira, segunda).Should().BeTrue($"as configurações congeladas devem coincidir: {primeira} / {segunda}");
    }

    private static void AssociarIdentificadores(JsonNode? primeira, JsonNode? segunda, Dictionary<string, string> identificadores)
    {
        if (primeira is JsonObject objeto && segunda is JsonObject outro)
        {
            if (Guid.TryParse(objeto["id"]?.ToString(), out Guid original) && Guid.TryParse(outro["id"]?.ToString(), out Guid novo))
                identificadores[novo.ToString()] = original.ToString();
            foreach ((string chave, JsonNode? valor) in objeto)
                AssociarIdentificadores(valor, outro[chave], identificadores);
        }
        else if (primeira is JsonArray lista && segunda is JsonArray outra)
        {
            for (int indice = 0; indice < Math.Min(lista.Count, outra.Count); indice++)
                AssociarIdentificadores(lista[indice], outra[indice], identificadores);
        }
    }

    private static void SubstituirIdentificadores(JsonNode? no, IReadOnlyDictionary<string, string> identificadores)
    {
        if (no is JsonObject objeto)
        {
            foreach ((string chave, JsonNode? valor) in objeto.ToArray())
                if (valor is JsonValue && identificadores.TryGetValue(valor.ToString(), out string? correspondente))
                    objeto[chave] = correspondente;
                else
                    SubstituirIdentificadores(valor, identificadores);
        }
        else if (no is JsonArray lista)
            foreach (JsonNode? item in lista)
                SubstituirIdentificadores(item, identificadores);
    }
}
