namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class IdentificadoresDosFormulariosNasRecusasDaPublicacaoTests(CascadingFixture fixture)
{
    private const string TerminaDepoisDaFase = "uniplus.selecao.formulario_processo.prazo_de_envio_termina_depois_da_fase";

    [Fact]
    public async Task Retificar_FaseEncurtada_IdentificaFormulario()
    {
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await SemearAsync(-1);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage publicada = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processo.Id, documento.Id);
        publicada.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicada.Content.ReadAsStringAsync());
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo.Id);
        EncurtarFase(configuracao);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo.Id));
        corpo["configuracao"] = configuracao;
        using HttpRequestMessage pedido = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processo.Id, corpo, etag, Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        await ConferirIdentificadorAsync(resposta, TerminaDepoisDaFase, "/formularios/0/fimDoEnvio");
    }

    [Fact]
    public async Task PublicarRascunho_FormulariosForaDeOrdem_TraduzPosicaoEIdentificaFormulario()
    {
        const string Conta = "conta_ficticia_formularios";
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        await cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(Conta, FormulariosForaDeOrdem);
        using HttpResponseMessage resposta = await cenario.PublicarAsync(Conta, rascunho);
        await ConferirIdentificadorAsync(resposta, TerminaDepoisDaFase, "/formularios/1/fimDoEnvio");
    }

    private static void EncurtarFase(JsonObject configuracao)
    {
        JsonNode formulario = configuracao["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!;
        string chave = formulario["faseChave"]!.GetValue<string>();
        JsonNode fase = configuracao["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.GetValue<string>() == chave)!;
        fase["fim"] = InstanteNoDocumento(fase["fim"]!.GetValue<DateTimeOffset>().AddHours(-1));
    }

    private static void FormulariosForaDeOrdem(JsonObject configuracao)
    {
        JsonArray formularios = configuracao["formularios"]!.AsArray();
        JsonNode inscricao = formularios.Single(f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!;
        JsonNode outro = inscricao.DeepClone();
        outro["codigo"] = "ZZZ_FICTICIO";
        outro["obrigatorio"] = false;
        formularios.Insert(0, outro);
        string chave = inscricao["faseChave"]!.GetValue<string>();
        JsonNode fase = configuracao["cronograma"]!["fases"]!.AsArray().Single(f => f!["chave"]!.GetValue<string>() == chave)!;
        inscricao["fimDoEnvio"] = InstanteNoDocumento(fase["fim"]!.GetValue<DateTimeOffset>().AddHours(1));
    }

    private static string InstanteNoDocumento(DateTimeOffset instante) =>
        instante.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task ConferirIdentificadorAsync(HttpResponseMessage resposta, string codigo, string campo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        JsonElement erro = problema.RootElement.GetProperty("errors").EnumerateArray().Single(e => e.GetProperty("code").GetString() == codigo);
        erro.GetProperty("field").GetString().Should().Be(campo);
        JsonElement identificador = erro.GetProperty("identificadores").EnumerateArray().Single();
        identificador.GetProperty("lista").GetString().Should().Be("formularios");
        identificador.GetProperty("identificador").GetString().Should().Be("INSCRICAO");
    }

    [Theory]
    [InlineData(0, "uniplus.selecao.formulario_processo.prazo_menor_que_inscricao")]
    [InlineData(1, "uniplus.selecao.formulario_processo.prazo_de_envio_comeca_antes_da_fase")]
    [InlineData(2, "uniplus.selecao.formulario_processo.prazo_de_envio_termina_depois_da_fase")]
    [InlineData(3, "uniplus.selecao.formulario_processo.prazo_de_envio_comeca_depois_do_fim")]
    public async Task Publicar_PrazoRecusado_IdentificaFormulario(int defeito, string codigo)
    {
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await SemearAsync(defeito);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processo.Id, documento.Id);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        JsonElement erro = problema.RootElement.GetProperty("errors").EnumerateArray().First(e => e.GetProperty("code").GetString() == codigo);
        JsonElement identificador = erro.GetProperty("identificadores").EnumerateArray().Single();
        identificador.GetProperty("lista").GetString().Should().Be("formularios");
        identificador.GetProperty("identificador").GetString().Should().Be("INSCRICAO");
    }

    private async Task<(ProcessoSeletivo, DocumentoAPublicar)> SemearAsync(int defeito)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Prazo do formulário {Guid.CreateVersion7()}",
            Complementar = processo => DeclararPrazo(processo, defeito),
        });
    }

    private static void DeclararPrazo(ProcessoSeletivo processo, int defeito)
    {
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.ColetaInscricao);
        DateTimeOffset inicio = fase.Inicio!.Value;
        DateTimeOffset fim = fase.Fim!.Value;
        processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.DeclararPrazoDeEnvio(Prazo(defeito, inicio, fim));
    }

    private static Unifesspa.UniPlus.Selecao.Domain.ValueObjects.JanelaDeTempo Prazo(int defeito, DateTimeOffset inicio, DateTimeOffset fim) => defeito switch
    {
        -1 => new(inicio, fim),
        1 => new(inicio.AddHours(-1), fim),
        2 => new(inicio, fim.AddHours(1)),
        3 => new(fim, inicio),
        _ => new(inicio, fim.AddHours(-1)),
    };
}
