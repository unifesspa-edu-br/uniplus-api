namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

/// <summary>
/// O que as classes de teste da importação de notas do ENEM têm em comum: o certame publicado com inscritos, o
/// formulário e a requisição autenticada, o envio do arquivo e a leitura da resposta.
/// </summary>
internal sealed class ApoioDaImportacaoDeNotasDeTeste
{
    public static readonly IReadOnlyList<PersonasDeTeste.PessoaFicticia> Pessoas = PersonasDeTeste.Candidatas;

    private readonly CascadingFixture _fixture;

    public ApoioDaImportacaoDeNotasDeTeste(CascadingFixture fixture) => _fixture = fixture;

    public sealed class Cenario(Publicado processo, IReadOnlyDictionary<int, Guid> inscricoes, CascadingFixture fixture, bool inscricoesAbertas = false, Func<HttpClient>? criarCliente = null)
    {
        private readonly Lazy<Task<Guid>> _envio = new(() => CriarEnvioAsync(processo, inscricoes, fixture, inscricoesAbertas, criarCliente));
        public Publicado Processo { get; } = processo;
        public IReadOnlyDictionary<int, Guid> Inscricoes { get; } = inscricoes;
        public string RotaDasInscricoesAindaSemLinha => Base.Replace("/lotes-de-notas", "/inscricoes-ainda-sem-linha", StringComparison.Ordinal);

        public string Base => BaseDaEdicao(Edicao);
        public string BaseDaEdicao(string edicao) => $"/api/selecao/processos-seletivos/{Processo.ProcessoId}/etapas/{Processo.EtapaDoEnemId}/edicoes-do-enem/{edicao}/lotes-de-notas";
        public Task<Guid> EnvioAsync() => _envio.Value;
        public Task<Guid> GerarOutroEnvioAsync() => CriarEnvioAsync(Processo, Inscricoes, fixture, inscricoesAbertas, criarCliente);
        public Task<Guid> EnvioDaEdicaoAsync(string edicao) => CriarEnvioAsync(Processo, Inscricoes, fixture, inscricoesAbertas, criarCliente, edicao);

        /// <summary>Registra, direto no banco, um envio de outra edição do mesmo processo e da mesma etapa.</summary>
        public Task<Guid> RegistrarEnvioDeOutraEdicaoAsync(string edicao) => RegistrarEnvioAsync(Processo, Inscricoes, fixture, edicao);
    }

    private static async Task<Guid> CriarEnvioAsync(Publicado processo, IReadOnlyDictionary<int, Guid> inscricoes, CascadingFixture fixture, bool abertas, Func<HttpClient>? criarCliente, string edicao = Edicao)
    {
        if (abertas) return await RegistrarEnvioAsync(processo, inscricoes, fixture, edicao);
        using HttpClient client = criarCliente?.Invoke() ?? fixture.Factory.CreateClient();
        string rota = $"/api/selecao/processos-seletivos/{processo.ProcessoId}/etapas/{processo.EtapaDoEnemId}/edicoes-do-enem/{edicao}/envios-ao-inep";
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, rota, JsonContent.Create(new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" }));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(System.Net.HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        return documento.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> RegistrarEnvioAsync(Publicado processo, IReadOnlyDictionary<int, Guid> inscricoes, CascadingFixture fixture, string edicao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OrigemDoAtoDaBanca origem = (await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(escopo.ServiceProvider, processo.ProcessoId)).Origem;
        GeracaoDeEnvioAoInep envio = GeracaoDeEnvioAoInep.Registrar(new(processo.ProcessoId, processo.EtapaDoEnemId, edicao), origem,
            CatalogoDeLeiautesDoInep.CodigoDoEnvioDoEnem, "v1", CatalogoDeLeiautesDoInep.EnemEnvioV1.Hash,
            new("conta-ficticia", null, DateTimeOffset.UnixEpoch), [.. inscricoes.Values]);
        banco.GeracoesDeEnvioAoInep.Add(envio);
        await banco.SaveChangesAsync();
        return envio.Id;
    }

    public Task<Cenario> NovoCenarioAsync(params int[] inscritas) => NovoCenarioAsync(inscritas, semSegundaOpcao: []);

    public async Task<Cenario> NovoCenarioAsync(int[] inscritas, int[] semSegundaOpcao, DateTimeOffset? fimDasInscricoes = null, bool comEliminacao = false, bool eliminacaoPorNota = false, Guid? unidadeDona = null)
    {
        Publicado publicado = await SemearEPublicarAsync(_fixture, fimDasInscricoes, comEliminacao: comEliminacao, eliminacaoPorNota: eliminacaoPorNota, unidadeDona: unidadeDona);
        Dictionary<int, Guid> inscricoes = await ImportacaoDeNotasDeTeste.InscreverAsync(_fixture, publicado, inscritas, semSegundaOpcao);

        return new Cenario(publicado, inscricoes, _fixture, fimDasInscricoes > DateTimeOffset.UtcNow);
    }

    public async Task CancelarAposEnvioAsync(Cenario cenario, int pessoa)
    {
        await cenario.EnvioAsync();
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IInscricaoRepository repositorio = escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>();
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(cenario.Inscricoes[pessoa]))!;
        inscricao.Cancelar(null, "conta-ficticia", DateTimeOffset.UtcNow, CenarioDaInscricaoGravada.PrecondicaoDe(inscricao))
            .IsSuccess.Should().BeTrue();
        await repositorio.AtualizarAsync(inscricao);
        await banco.SaveChangesAsync();
    }

    public static async Task<MultipartFormDataContent> FormularioAsync(
        Cenario cenario, byte[] arquivo, string tipo = "text/plain", string? envioId = null,
        string? numeroDaParte = "1", bool omitirEnvioId = false)
    {
        string? envio = omitirEnvioId ? null : envioId ?? (await cenario.EnvioAsync()).ToString();
        return Formulario(arquivo, tipo, envioId: envio, numeroDaParte: numeroDaParte);
    }

    public static MultipartFormDataContent Formulario(
        byte[] arquivo, string tipo = "text/plain", string leiaute = "INEP_ENEM_RETORNO", string versao = "v1",
        string? envioId = null, string? numeroDaParte = null)
    {
        MultipartFormDataContent formulario = new();
        ByteArrayContent conteudo = new(arquivo);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue(tipo);
        formulario.Add(conteudo, "arquivo", "retorno.txt");
        formulario.Add(new StringContent(leiaute), "leiauteCodigo");
        formulario.Add(new StringContent(versao), "leiauteVersao");
        if (envioId is not null) formulario.Add(new StringContent(envioId), "envioId");
        if (numeroDaParte is not null) formulario.Add(new StringContent(numeroDaParte), "numeroDaParte");
        return formulario;
    }

    public static HttpRequestMessage Requisicao(HttpMethod metodo, string url, HttpContent? corpo = null, string? papel = "plataforma-admin")
    {
        HttpRequestMessage request = new(metodo, new Uri(url, UriKind.Relative)) { Content = corpo };
        if (papel is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, papel);
        }

        return request;
    }

    public static async Task<HttpResponseMessage> ImportarAsync(HttpClient client, Cenario cenario, byte[] arquivo, string tipo = "text/plain")
    {
        using MultipartFormDataContent formulario = await FormularioAsync(cenario, arquivo, tipo);
        using HttpRequestMessage request = Requisicao(HttpMethod.Post, cenario.Base, formulario);
        return await client.SendAsync(request);
    }

    /// <summary>
    /// A importação lê a versão vigente no instante, e não a de maior número: a retificação gravada vigora um segundo depois da
    /// versão que ela sucede, então o teste espera esse instante passar antes de enviar a requisição que a pressupõe vigente.
    /// </summary>
    public static async Task AguardarVigenciaAsync(DateTimeOffset vigenteAPartirDe)
    {
        TimeSpan falta = vigenteAPartirDe - DateTimeOffset.UtcNow;
        if (falta > TimeSpan.Zero)
        {
            await Task.Delay(falta + TimeSpan.FromMilliseconds(50));
        }
    }

    public static async Task<JsonDocument> LerAsync(HttpResponseMessage resposta) =>
        JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());

    public static async Task<string?> CodigoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument doc = await LerAsync(resposta);
        return doc.RootElement.GetProperty("code").GetString();
    }

    public static async Task<int> QuantidadeDeLotesAsync(HttpClient client, Cenario cenario)
    {
        using HttpRequestMessage request = Requisicao(HttpMethod.Get, cenario.Base);
        using JsonDocument doc = await LerAsync(await client.SendAsync(request));
        return doc.RootElement.GetArrayLength();
    }

    public static async Task<Guid> IdDoLoteAsync(HttpResponseMessage resposta)
    {
        using JsonDocument doc = await LerAsync(resposta);
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    public static byte[] Arquivo(int pessoa) => Bytes([Linha(Pessoas[pessoa], pessoa + 1)]);
}
