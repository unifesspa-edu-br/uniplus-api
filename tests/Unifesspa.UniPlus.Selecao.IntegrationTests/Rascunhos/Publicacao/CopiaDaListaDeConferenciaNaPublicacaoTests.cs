namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;

[Collection(CascadingCollection.Name)]
public sealed class CopiaDaListaDeConferenciaNaPublicacaoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Conta = "conta_ficticia_lista_publicacao";
    private const string Admin = "/api/configuracao/admin/listas-de-conferencia";

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);

    [Fact]
    public async Task Publicar_CondicaoIndisponivelCopiadaOuDigitada_RecusaDaMesmaForma()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture, comCicloDeRecurso: true);
        await ConcederAsync(cenario);
        (_, JsonArray itens) = await CadastrarELerAsync(cenario, ItensCondicionais());
        RascunhoPronto copiado = await cenario.CriarRascunhoCompletoAsync(Conta, d => PrepararIndisponibilidade(d, itens));
        RascunhoPronto digitado = await cenario.CriarRascunhoCompletoAsync(Conta, d => PrepararDigitado(copiado.Documento, d));
        using HttpResponseMessage primeira = await cenario.PublicarAsync(Conta, copiado);
        using HttpResponseMessage segunda = await cenario.PublicarAsync(Conta, digitado);
        await ConferirRecusasAsync(primeira, segunda);
    }

    [Fact]
    public async Task Publicar_ListaDepoisAlteradaEDesativada_PreservaBancaEVersao()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        await ConcederAsync(cenario);
        (Guid lista, JsonArray itens) = await CadastrarELerAsync(cenario, ItensValidos());
        RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(Conta, d => Banca(d)["itensDeConferencia"] = CondicoesNoDocumento.ParaItens(itens));
        using HttpResponseMessage publicada = await cenario.PublicarAsync(Conta, rascunho);
        publicada.StatusCode.Should().Be(HttpStatusCode.Created, await publicada.Content.ReadAsStringAsync());
        (string banca, string congelada) = await EstadoAsync(rascunho.Id);
        ConferirItensCongelados(congelada);
        await AlterarEDesativarAsync(cenario, lista);
        (await EstadoAsync(rascunho.Id)).Should().Be((banca, congelada));
    }

    private async Task ConcederAsync(CenarioDaPublicacaoDoRascunho cenario)
    {
        await cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        IServiceProvider servicos = fixture.Factory.Services;
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(servicos, PermissaoConfiguracao.ListasDeConferenciaManter.Codigo, PermissaoConfiguracao.ListasDeConferenciaConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(servicos, Conta, perfil, EscopoDaConcessao.DaInstituicao());
    }

    private static JsonArray ItensCondicionais() => JsonNode.Parse("""
        [{"chave":"documento","texto":"Conferir documento","condicoes":[[{"dado":"QUILOMBOLA","operador":"IGUAL","valor":true}]]}]
        """)!.AsArray();

    private static JsonArray ItensValidos() => JsonNode.Parse("""
        [{"chave":"documento","texto":"Conferir documento"},{"chave":"declaracao","texto":"Conferir declaração"}]
        """)!.AsArray();

    private static JsonNode Banca(JsonObject documento) => documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!;

    private static void ConferirItensCongelados(string congelada)
    {
        JsonArray itens = JsonNode.Parse(congelada)!["cronogramaFases"]!["fases"]![0]!["bancasRequeridas"]![0]!["itensDeConferencia"]!.AsArray();
        itens.Select(i => i!["chave"]!.GetValue<string>()).Should().Equal("documento", "declaracao");
        itens.Select(i => i!["texto"]!.GetValue<string>()).Should().Equal("Conferir documento", "Conferir declaração");
    }

    private static void PrepararIndisponibilidade(JsonObject documento, JsonArray itens)
    {
        JsonNode fase = documento["cronograma"]!["fases"]!.AsArray().Single(f => f!["tipoFaseCodigo"]!.GetValue<string>() == "INSCRICAO")!;
        JsonObject banca = Banca(documento).DeepClone().AsObject();
        banca.Remove("id");
        banca["chave"] = "banca_copia";
        banca["itensDeConferencia"] = CondicoesNoDocumento.ParaItens(itens);
        fase["bancasRequeridas"] = new JsonArray(banca);
        AcrescentarFormularioFacultativo(documento, fase);
    }

    private static void AcrescentarFormularioFacultativo(JsonObject documento, JsonNode fase)
    {
        JsonArray formularios = documento["formularios"]!.AsArray();
        JsonObject formulario = formularios.Single(f => f!["codigo"]!.GetValue<string>() == "RECURSO_RESULTADO")!.DeepClone().AsObject();
        formulario.Remove("id");
        formulario["codigo"] = "FORMULARIO_FACULTATIVO";
        formulario["faseChave"] = fase["chave"]!.DeepClone();
        formulario["itens"] = JsonNode.Parse("""
            [{"codigoDoDado":"QUILOMBOLA","paginaCodigo":"DADOS","ordem":0,"rotulo":"Quilombola","obrigatoriedade":{"tipo":"SEMPRE"}}]
            """);
        formularios.Add(formulario);
    }

    private static void PrepararDigitado(JsonObject origem, JsonObject destino)
    {
        JsonNode identificador = destino["identificacao"]!["identificadorLegivel"]!.DeepClone();
        destino.Clear();
        foreach ((string chave, JsonNode? valor) in origem) destino[chave] = valor?.DeepClone();
        destino["identificacao"]!["identificadorLegivel"] = identificador;
        JsonNode fase = destino["cronograma"]!["fases"]!.AsArray().Single(f => f!["tipoFaseCodigo"]!.GetValue<string>() == "INSCRICAO")!;
        fase["bancasRequeridas"]![0]!["itensDeConferencia"] = CondicoesNoDocumento.ParaItens(ItensCondicionais());
    }

    private static async Task ConferirRecusasAsync(HttpResponseMessage primeira, HttpResponseMessage segunda)
    {
        string corpo1 = await primeira.Content.ReadAsStringAsync();
        string corpo2 = await segunda.Content.ReadAsStringAsync();
        primeira.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo1);
        segunda.StatusCode.Should().Be(primeira.StatusCode, corpo2);
        JsonArray erros1 = JsonNode.Parse(corpo1)!["errors"]!.AsArray();
        JsonArray erros2 = JsonNode.Parse(corpo2)!["errors"]!.AsArray();
        erros1.Select(e => (e!["code"]!.ToString(), e["field"]!.ToString())).Should().Equal(erros2.Select(e => (e!["code"]!.ToString(), e["field"]!.ToString())));
        erros1.Should().Contain(e => e!["code"]!.ToString() == "uniplus.selecao.documento_exigido.dado_de_formulario_nao_alcancado");
    }

    private static async Task<(Guid, JsonArray)> CadastrarELerAsync(CenarioDaPublicacaoDoRascunho cenario, JsonArray itens)
    {
        JsonObject corpo = new() { ["codigo"] = $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(), ["nome"] = "Lista fictícia", ["itens"] = itens.DeepClone() };
        using HttpResponseMessage criada = await EnviarAsync(cenario, HttpMethod.Post, Admin, corpo);
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        Guid id = await criada.Content.ReadFromJsonAsync<Guid>();
        using HttpResponseMessage leitura = await EnviarAsync(cenario, HttpMethod.Get, $"{Admin}/{id}");
        leitura.StatusCode.Should().Be(HttpStatusCode.OK, await leitura.Content.ReadAsStringAsync());
        return (id, (await leitura.Content.ReadFromJsonAsync<JsonNode>())!["itens"]!.AsArray());
    }

    private static async Task AlterarEDesativarAsync(CenarioDaPublicacaoDoRascunho cenario, Guid id)
    {
        JsonObject alterada = new() { ["nome"] = "Lista alterada", ["itens"] = new JsonArray(new JsonObject { ["chave"] = "outro", ["texto"] = "Outro item" }) };
        using HttpResponseMessage alteracao = await EnviarAsync(cenario, HttpMethod.Put, $"{Admin}/{id}", alterada);
        alteracao.StatusCode.Should().Be(HttpStatusCode.NoContent, await alteracao.Content.ReadAsStringAsync());
        using HttpResponseMessage desativacao = await EnviarAsync(cenario, HttpMethod.Delete, $"{Admin}/{id}");
        desativacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await desativacao.Content.ReadAsStringAsync());
        using HttpResponseMessage leitura = await EnviarAsync(cenario, HttpMethod.Get, $"{Admin}/{id}");
        JsonNode cadastro = (await leitura.Content.ReadFromJsonAsync<JsonNode>())!;
        cadastro["ativo"]!.GetValue<bool>().Should().BeFalse();
        cadastro["itens"]![0]!["chave"]!.GetValue<string>().Should().Be("outro");
    }

    private static async Task<HttpResponseMessage> EnviarAsync(CenarioDaPublicacaoDoRascunho cenario, HttpMethod metodo, string rota, JsonNode? corpo = null)
    {
        using HttpClient cliente = cenario.HostProprio!.CreateClient();
        using HttpRequestMessage pedido = ClienteDoRascunhoDeTeste.Requisicao(Conta, metodo, rota, corpo?.ToJsonString(), chave: Guid.NewGuid().ToString());
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        return await cliente.SendAsync(pedido);
    }

    private async Task<(string Banca, string Congelada)> EstadoAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo lido = await banco.ProcessosSeletivos.AsNoTracking().Include(p => p.IdentidadesDasBancas)
            .ThenInclude(b => b.ItensDeConferencia).ThenInclude(i => i.Condicoes).AsSplitQuery().SingleAsync(p => p.Id == processo);
        ItemDeConferencia[] itens = [.. lido.IdentidadesDasBancas.Single(b => b.ItensDeConferencia.Any(i => i.Chave.Valor == "declaracao")).ItensDeConferencia.OrderBy(i => i.Posicao)];
        itens.Select(i => i.Chave.Valor).Should().Equal("documento", "declaracao");
        string banca = JsonSerializer.Serialize(itens.Select(i => new { i.Id, i.Posicao, Chave = i.Chave.Valor, i.Texto, i.CondicoesDeclaradas, i.Condicoes }));
        string congelada = await banco.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processo && v.NumeroVersao == 1).Select(v => v.ConfiguracaoCongelada).SingleAsync();
        return (banca, congelada);
    }
}
