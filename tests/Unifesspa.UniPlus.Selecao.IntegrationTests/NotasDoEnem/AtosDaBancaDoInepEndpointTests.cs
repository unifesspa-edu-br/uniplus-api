namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// Os atos do INEP exigem a banca da fase: gerar e importar são da presidência exercida (titular, ou o vice enquanto a
/// substituição registrada vale), e consultar basta estar designado à banca. Quem não pode recebe o mesmo 404 do processo
/// inexistente, antes de qualquer leitura do conteúdo da requisição.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class AtosDaBancaDoInepEndpointTests(CascadingFixture fixture)
{
    private const string CodigoDoProcessoInexistente = "uniplus.selecao.processo_seletivo.nao_encontrado";

    private static readonly SemaphoreSlim Trava = new(1, 1);
    private static Publicado? _publicado;

    private async Task<Publicado> PublicadoAsync()
    {
        await Trava.WaitAsync();
        try
        {
            return _publicado ??= await SemearEPublicarAsync(fixture);
        }
        finally
        {
            Trava.Release();
        }
    }

    /// <summary>Um processo sem designação alguma: a banca admite uma só presidência e um só vice vigentes, e cada teste escolhe os seus.</summary>
    private Task<Publicado> ProcessoLivreAsync() => SemearEPublicarSemDesignacaoAsync(fixture);

    private static string Edicoes(Publicado p) =>
        $"/api/selecao/processos-seletivos/{p.ProcessoId}/etapas/{p.EtapaDoEnemId}/edicoes-do-enem/{Edicao}";

    private static string NovaConta() => $"banca.inep.{Guid.NewGuid():N}";

    private static PessoaDaBanca Pessoa(string conta) => new(TestAuthHandler.DefaultIssuer, conta);

    private async Task ConcederNaUnidadeDaFaseAsync(string conta, params PermissaoSelecao[] permissoes)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [.. permissoes.Select(static p => p.Codigo)]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }

    private async Task<HttpResponseMessage> EnviarAsync(string conta, HttpMethod metodo, string url, HttpContent? corpo = null)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(metodo, new Uri(url, UriKind.Relative)) { Content = corpo };
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await client.SendAsync(request);
    }

    private Task<HttpResponseMessage> GerarAsync(string conta, Publicado p) =>
        EnviarAsync(conta, HttpMethod.Post, $"{Edicoes(p)}/envios-ao-inep", JsonContent.Create(new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" }));

    private Task<HttpResponseMessage> ListarEnviosAsync(string conta, Publicado p) =>
        EnviarAsync(conta, HttpMethod.Get, $"{Edicoes(p)}/envios-ao-inep");

    private Task<HttpResponseMessage> ListarEdicoesAsync(string conta, Publicado p) =>
        EnviarAsync(conta, HttpMethod.Get, $"/api/selecao/processos-seletivos/{p.ProcessoId}/etapas/{p.EtapaDoEnemId}/edicoes-do-enem");

    private static async Task<string?[]> CodigosDasEdicoesAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return [.. documento.RootElement.EnumerateArray().Select(static edicao => edicao.GetProperty("edicao").GetString())];
    }

    private async Task<DesignacaoNaBanca> DesignarAsync(string conta, Publicado p, FuncaoNaBanca funcao, TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular) =>
        await ProcessoDoEnemPublicadoDeTeste.DesignarAsync(fixture, p.ProcessoId, Pessoa(conta), funcao, titularidade);

    /// <summary>Um processo próprio, com um vice que substitui a presidência no período dado: dois vices vigentes na mesma banca não cabem.</summary>
    private async Task<(Publicado Processo, string Vice)> ProcessoComViceSubstitutoAsync(TimeSpan inicio, TimeSpan fim)
    {
        Publicado p = await ProcessoLivreAsync();
        DesignacaoNaBanca presidencia = await DesignarAsync(NovaConta(), p, FuncaoNaBanca.Presidencia);
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosInepGerar);
        DesignacaoNaBanca vice = await DesignarAsync(conta, p, FuncaoNaBanca.VicePresidencia);
        await SubstituirAsync(p, presidencia, vice, inicio, fim);
        return (p, conta);
    }

    private async Task<SubstituicaoNaBanca> SubstituirAsync(Publicado p, DesignacaoNaBanca presidencia, DesignacaoNaBanca vice, TimeSpan inicio, TimeSpan fim)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(
            presidencia.BancaId, presidencia.Id, vice.Id, PeriodoDaSubstituicao.Criar(agora + inicio, agora + fim),
            Pessoa("autora-da-portaria"), TextoSensivelCifrado.Reidratar([1, 2, 3]), agora.AddDays(-10));
        db.Add(substituicao);
        await db.SaveChangesAsync();
        return substituicao;
    }

    private async Task EncerrarSubstituicaoAsync(SubstituicaoNaBanca substituicao)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        SubstituicaoNaBanca gravada = await db.Set<SubstituicaoNaBanca>().SingleAsync(item => item.Id == substituicao.Id);
        gravada.AnteciparFim(DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
    }

    private static async Task ConferirNaoEncontradoAsync(HttpResponseMessage resposta, string motivo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, motivo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        documento.RootElement.GetProperty("code").GetString().Should().Be(CodigoDoProcessoInexistente, motivo);
    }

    private static void ConferirAutorizado(HttpResponseMessage resposta, string motivo) =>
        resposta.StatusCode.Should().NotBe(HttpStatusCode.NotFound, motivo).And.NotBe(HttpStatusCode.Forbidden, motivo).And.NotBe(HttpStatusCode.Unauthorized, motivo);

    [Fact(DisplayName = "o titular da presidência sem substituição gera o envio e consulta o que foi gerado")]
    public async Task Titular_SemSubstituicao_GeraEConsulta()
    {
        Publicado p = await ProcessoLivreAsync();
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosInepGerar, PermissaoSelecao.EnviosDoInepConsultar);
        await DesignarAsync(conta, p, FuncaoNaBanca.Presidencia);

        using HttpResponseMessage gera = await GerarAsync(conta, p);
        using HttpResponseMessage consulta = await ListarEnviosAsync(conta, p);

        ConferirAutorizado(gera, "o titular exerce a presidência");
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "o vice gera o envio enquanto a substituição vale e é recusado antes e depois dela")]
    public async Task Vice_DentroEForaDoPeriodoDaSubstituicao()
    {
        (Publicado comSubstituicao, string vigente) = await ProcessoComViceSubstitutoAsync(TimeSpan.FromHours(-1), TimeSpan.FromDays(1));
        (Publicado comSubstituicaoVencida, string vencida) = await ProcessoComViceSubstitutoAsync(TimeSpan.FromDays(-3), TimeSpan.FromDays(-2));

        using HttpResponseMessage dentro = await GerarAsync(vigente, comSubstituicao);
        using HttpResponseMessage fora = await GerarAsync(vencida, comSubstituicaoVencida);

        ConferirAutorizado(dentro, "o vice exerce a presidência durante a substituição");
        await ConferirNaoEncontradoAsync(fora, "a substituição do vice já terminou");
    }

    [Fact(DisplayName = "o titular cuja presidência foi substituída não gera nem consulta, e volta a consultar quando a substituição termina")]
    public async Task PresidenciaSubstituida_NaoGeraNemConsulta_ETitularVolta()
    {
        (Publicado p, string titular, SubstituicaoNaBanca substituicao) = await ProcessoComPresidenciaSubstituidaAsync();

        using HttpResponseMessage gera = await GerarAsync(titular, p);
        using HttpResponseMessage consulta = await ListarEnviosAsync(titular, p);
        await EncerrarSubstituicaoAsync(substituicao);
        using HttpResponseMessage depois = await ListarEnviosAsync(titular, p);

        await ConferirNaoEncontradoAsync(gera, "a presidência está substituída");
        await ConferirNaoEncontradoAsync(consulta, "o titular substituído não atua enquanto a substituição vale");
        depois.StatusCode.Should().Be(HttpStatusCode.OK, "o titular volta quando a substituição termina");
    }

    private async Task<(Publicado Processo, string Titular, SubstituicaoNaBanca Substituicao)> ProcessoComPresidenciaSubstituidaAsync()
    {
        Publicado p = await ProcessoLivreAsync();
        string titular = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(titular, PermissaoSelecao.EnviosInepGerar, PermissaoSelecao.EnviosDoInepConsultar);
        DesignacaoNaBanca presidencia = await DesignarAsync(titular, p, FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = await DesignarAsync(NovaConta(), p, FuncaoNaBanca.VicePresidencia);
        return (p, titular, await SubstituirAsync(p, presidencia, vice, TimeSpan.FromHours(-1), TimeSpan.FromDays(1)));
    }

    [Fact(DisplayName = "a concessão sem designação à banca é recusada em todos os atos, com o mesmo 404, e sem login é 401")]
    public async Task ConcessaoSemDesignacao_SequenciaDeRecusas()
    {
        Publicado p = await PublicadoAsync();
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosInepGerar, PermissaoSelecao.NotasEnemImportar,
            PermissaoSelecao.EnviosDoInepConsultar, PermissaoSelecao.LotesDoRetornoDoInepConsultar);

        foreach ((HttpMethod metodo, string rota) in AtosDoInep())
        {
            using HttpResponseMessage resposta = await EnviarAsync(conta, metodo, Edicoes(p) + rota);
            await ConferirNaoEncontradoAsync(resposta, $"{metodo} {rota}");
        }

        await ConferirSemLoginAsync(p);
    }

    private static (HttpMethod Metodo, string Rota)[] AtosDoInep() =>
    [
        (HttpMethod.Post, "/envios-ao-inep"), (HttpMethod.Get, "/envios-ao-inep"), (HttpMethod.Post, "/lotes-de-notas"),
        (HttpMethod.Get, "/lotes-de-notas"), (HttpMethod.Get, $"/lotes-de-notas/{Guid.CreateVersion7()}"), (HttpMethod.Get, "/inscricoes-ainda-sem-linha"),
    ];

    private async Task ConferirSemLoginAsync(Publicado p)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage semLogin = await client.GetAsync(new Uri($"{Edicoes(p)}/envios-ao-inep", UriKind.Relative));
        semLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "a designação a outra banca ou a outro processo não vale neste processo")]
    public async Task DesignacaoDeOutroProcesso_NaoVale()
    {
        Publicado p = await PublicadoAsync();
        Publicado outro = await ProcessoLivreAsync();
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosInepGerar, PermissaoSelecao.EnviosDoInepConsultar);
        await DesignarAsync(conta, outro, FuncaoNaBanca.Presidencia);

        using HttpResponseMessage gera = await GerarAsync(conta, p);
        using HttpResponseMessage consulta = await ListarEnviosAsync(conta, p);
        using HttpResponseMessage noOutro = await ListarEnviosAsync(conta, outro);

        await ConferirNaoEncontradoAsync(gera, "designada em outro processo");
        await ConferirNaoEncontradoAsync(consulta, "designada em outro processo");
        noOutro.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "a designação revogada deixa de valer no ato seguinte")]
    public async Task DesignacaoRevogada_DeixaDeValer()
    {
        Publicado p = await PublicadoAsync();
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosDoInepConsultar);
        DesignacaoNaBanca designacao = await DesignarAsync(conta, p, FuncaoNaBanca.Integrante);
        using (HttpResponseMessage antes = await ListarEnviosAsync(conta, p))
        {
            antes.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        await RevogarAsync(designacao);

        using HttpResponseMessage depois = await ListarEnviosAsync(conta, p);
        await ConferirNaoEncontradoAsync(depois, "a designação foi revogada");
    }

    [Fact(DisplayName = "a recusa vem antes de ler o arquivo: o tipo errado não designado é 404, e não 415")]
    public async Task Importar_SemDesignacao_RecusaAntesDoCorpo()
    {
        Publicado p = await PublicadoAsync();
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.NotasEnemImportar);
        using MultipartFormDataContent formulario = new();
        ByteArrayContent arquivo = new([1, 2, 3]);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        formulario.Add(arquivo, "arquivo", "retorno.pdf");

        using HttpResponseMessage resposta = await EnviarAsync(conta, HttpMethod.Post, $"{Edicoes(p)}/lotes-de-notas", formulario);

        await ConferirNaoEncontradoAsync(resposta, "quem não pode não chega ao arquivo");
    }

    [Fact(DisplayName = "a edição não prevista é recusada em todos os atos com 422, mesmo para a presidência")]
    public async Task EdicaoNaoPrevista_SequenciaDeRecusas()
    {
        Publicado p = await ProcessoLivreAsync();
        string conta = await ContaNaPresidenciaComAsPermissoesDoInepAsync(p);
        string edicaoSemFase = Edicoes(p).Replace($"/edicoes-do-enem/{Edicao}", "/edicoes-do-enem/2024", StringComparison.Ordinal);

        foreach ((HttpMethod metodo, string rota) in AtosDoInep())
        {
            using HttpResponseMessage resposta = await EnviarAsync(conta, metodo, edicaoSemFase + rota, CorpoDoAto(metodo, rota));
            await ConferirEdicaoNaoAdmitidaAsync(resposta);
        }

        using HttpResponseMessage naEdicaoDaFase = await ListarEnviosAsync(conta, p);
        naEdicaoDaFase.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static HttpContent? CorpoDoAto(HttpMethod metodo, string rota)
    {
        if (metodo != HttpMethod.Post) return null;
        if (rota == "/envios-ao-inep")
            return JsonContent.Create(new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" });
        return ApoioDaImportacaoDeNotasDeTeste.Formulario([65], envioId: Guid.CreateVersion7().ToString(), numeroDaParte: "1");
    }

    private static async Task ConferirEdicaoNaoAdmitidaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        documento.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.notas_do_enem.edicao_nao_admitida");
    }

    private async Task<string> ContaNaPresidenciaComAsPermissoesDoInepAsync(Publicado p)
    {
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosInepGerar, PermissaoSelecao.NotasEnemImportar,
            PermissaoSelecao.EnviosDoInepConsultar, PermissaoSelecao.LotesDoRetornoDoInepConsultar);
        await DesignarAsync(conta, p, FuncaoNaBanca.Presidencia);
        return conta;
    }

    [Fact(DisplayName = "a lista de edições recusa com 404 quem tem a concessão sem a designação à banca e quem tem a designação sem a concessão, e sem login é 401")]
    public async Task ListarEdicoes_SemDesignacaoOuSemConcessao_RecusaComNaoEncontrado()
    {
        Publicado p = await PublicadoAsync();
        string semDesignacao = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(semDesignacao, PermissaoSelecao.EnviosDoInepConsultar);
        string semConcessao = NovaConta();
        await DesignarAsync(semConcessao, p, FuncaoNaBanca.Integrante);

        using HttpResponseMessage primeira = await ListarEdicoesAsync(semDesignacao, p);
        using HttpResponseMessage segunda = await ListarEdicoesAsync(semConcessao, p);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage semLogin = await client.GetAsync(new Uri($"/api/selecao/processos-seletivos/{p.ProcessoId}/etapas/{p.EtapaDoEnemId}/edicoes-do-enem", UriKind.Relative));

        await ConferirNaoEncontradoAsync(primeira, "a concessão sem designação à banca");
        await ConferirNaoEncontradoAsync(segunda, "a designação sem a concessão de consulta");
        semLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "a pessoa designada à banca lista as edições previstas pela etapa")]
    public async Task ListarEdicoes_DesignadaAUmaBanca_VeAsEdicoesDaEtapa()
    {
        Publicado p = await ProcessoLivreAsync();
        string conta = NovaConta();
        await ConcederNaUnidadeDaFaseAsync(conta, PermissaoSelecao.EnviosDoInepConsultar);
        await DesignarAsync(conta, p, FuncaoNaBanca.Integrante);

        using HttpResponseMessage resposta = await ListarEdicoesAsync(conta, p);

        (await CodigosDasEdicoesAsync(resposta)).Should().Equal(Edicao, "2026");
    }

    [Fact(DisplayName = "o titular cuja presidência foi substituída não lista as edições enquanto a substituição vale, e volta a listar quando ela termina")]
    public async Task ListarEdicoes_PresidenciaSubstituida_RecusaEDepoisVolta()
    {
        (Publicado p, string titular, SubstituicaoNaBanca substituicao) = await ProcessoComPresidenciaSubstituidaAsync();

        using HttpResponseMessage durante = await ListarEdicoesAsync(titular, p);
        await EncerrarSubstituicaoAsync(substituicao);
        using HttpResponseMessage depois = await ListarEdicoesAsync(titular, p);

        await ConferirNaoEncontradoAsync(durante, "o titular substituído não atua enquanto a substituição vale");
        (await CodigosDasEdicoesAsync(depois)).Should().Equal(Edicao, "2026");
    }

    private async Task RevogarAsync(DesignacaoNaBanca designacao)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DesignacaoNaBanca viva = await db.Set<DesignacaoNaBanca>().SingleAsync(d => d.Id == designacao.Id);
        viva.Revogar(Pessoa("autora-da-portaria"), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
    }
}
