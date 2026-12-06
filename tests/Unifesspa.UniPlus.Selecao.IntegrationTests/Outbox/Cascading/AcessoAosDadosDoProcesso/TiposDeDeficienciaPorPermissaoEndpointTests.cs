namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCascading")]
public sealed class TiposDeDeficienciaPorPermissaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Dado = "TIPO_DEFICIENCIA";
    private const string Visual = "DEFICIENCIA_VISUAL";
    private const string Tea = "TEA";
    private const string RotuloVisual = "Deficiência visual";
    private const string RotuloTea = "Transtorno do espectro autista";
    private readonly ConcessoesDasPersonas _concessoes = new(fixture);
    private readonly RequisicoesAutenticadas _http = new(fixture);

    public Task InitializeAsync() => _concessoes.RemoverDeTodasAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Detalhe_ComPermissaoDeDadosSensiveis_ExibeOsDoisTiposDeDeficiencia()
    {
        (Guid processo, Guid unidade, Guid inscricao) = await SemearAsync();
        await _concessoes.ConcederAsync(PersonasDoAcesso.Betina, unidade, PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        using HttpResponseMessage resposta = await _http.GetAsync(PersonasDoAcesso.Betina, Rota(processo, inscricao));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement item = Itens(json.RootElement).Single(static i => i.GetProperty("dadoCodigo").GetString() == Dado);
        item.GetProperty("valor").EnumerateArray().Select(static v => v.GetProperty("codigo").GetString()).Should().Equal(Visual, Tea);
    }

    [Fact]
    public async Task Detalhe_SemPermissaoDeDadosSensiveis_OmiteOsTiposDeDeficiencia()
    {
        (Guid processo, Guid unidade, Guid inscricao) = await SemearAsync();
        await _concessoes.ConcederAsync(PersonasDoAcesso.Leandro, unidade, PermissaoSelecao.InscricoesConsultar);
        using HttpResponseMessage resposta = await _http.GetAsync(PersonasDoAcesso.Leandro, Rota(processo, inscricao));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        Itens(json.RootElement).Should().NotContain(static i => i.GetProperty("dadoCodigo").GetString() == Dado);
        NaoRevelaTipos(json.RootElement);
    }

    [Fact]
    public async Task Detalhe_SemPermissaoDeConsultarInscricoes_RecusaSemRepetirOsTipos()
    {
        (Guid processo, _, Guid inscricao) = await SemearAsync();
        using HttpResponseMessage resposta = await _http.GetAsync(PersonasDoAcesso.Leandro, Rota(processo, inscricao));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        if (!string.IsNullOrWhiteSpace(corpo))
        {
            using JsonDocument json = JsonDocument.Parse(corpo);
            NaoRevelaTipos(json.RootElement);
        }
    }

    private async Task<(Guid Processo, Guid Unidade, Guid Inscricao)> SemearAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = CriarProcesso();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo, Valores());
        Guid versao = await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processo.Id).Select(v => v.Id).SingleAsync();
        Inscricao inscricao = InscricaoEnviada(processo.Id, versao);
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
        return (processo.Id, processo.UnidadeAdministradoraOrigemId, inscricao.Id);
    }

    private static ProcessoSeletivo CriarProcesso()
    {
        DadoColetado campo = DadoColetadoDeTeste.Coletando(Dado, 2).DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("SENSIVEL").NaSecao(FormularioDeTeste.Secao).Construir();
        return ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao($"Tipos de deficiência {Guid.CreateVersion7()}", camposAdicionais: [campo]);
    }

    private static Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> Valores() => new(StringComparer.Ordinal)
    {
        [Dado] = [new(Visual, RotuloVisual, 0), new(Tea, RotuloTea, 1)],
    };

    private static Inscricao InscricaoEnviada(Guid processo, Guid versao)
    {
        Inscricao inicial = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, processo, "conta-fernanda", TestAuthHandler.DefaultIssuer, versao);
        Dictionary<string, JsonElement> respostas = new(inicial.Formulario.Preenchimento.Respostas, StringComparer.Ordinal) { [Dado] = JsonSerializer.SerializeToElement(new[] { Visual, Tea }) };
        Dictionary<string, DefinicaoDaResposta> definicoes = new(inicial.Formulario.DefinicoesDasRespostas, StringComparer.Ordinal) { [Dado] = new(TipoDoValorDeResposta.Opcao, true, false) };
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(versao,
            inicial.Formulario.Preenchimento.ComRespostas(respostas),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal), definicoes, FormulariosDoProcessoDeTeste.Produtores(definicoes.Keys, []));
        return Inscricao.Reidratar(inicial.Id, processo, inicial.Titular,
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, "000001", CancelamentoDaInscricao.Reidratar(null, null, null)),
            formulario, 1, new DatasDeGravacaoDaInscricao(default, null));
    }

    private static string Rota(Guid processo, Guid inscricao) => $"/api/selecao/processos-seletivos/{processo}/inscricoes/{inscricao}";

    private static IEnumerable<JsonElement> Itens(JsonElement detalhe) =>
        detalhe.GetProperty("secoes").EnumerateArray().SelectMany(static s => s.GetProperty("itens").EnumerateArray());

    private static void NaoRevelaTipos(JsonElement elemento)
    {
        if (elemento.ValueKind == JsonValueKind.String) ConferirTexto(elemento.GetString()!);
        if (elemento.ValueKind == JsonValueKind.Array)
            foreach (JsonElement item in elemento.EnumerateArray()) NaoRevelaTipos(item);
        if (elemento.ValueKind == JsonValueKind.Object)
            foreach (JsonProperty propriedade in elemento.EnumerateObject())
            {
                ConferirTexto(propriedade.Name);
                NaoRevelaTipos(propriedade.Value);
            }
    }

    private static void ConferirTexto(string texto) =>
        texto.Should().NotContain(Visual).And.NotContain(Tea).And.NotContain(RotuloVisual).And.NotContain(RotuloTea);
}
