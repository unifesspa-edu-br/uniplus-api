namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Perfis;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;

/// <summary>
/// Base das suítes dos pedidos de concessão pelo host real. As personas são as do portal: Diogo e Isabella são gestores
/// de acessos (Isabella também exerce a proteção de dados), Marlene é da proteção de dados, Betina coordena a equipe do
/// CEPS e Leandro é o beneficiário.
/// </summary>
public abstract class PedidosDeConcessaoTestBase
{
    internal const string Rota = "/api/autorizacao/pedidos-de-concessao";
    internal const string AprovarFuncional = "autorizacao:pedidos:aprovar-funcional";
    internal const string AprovarProtecaoDeDados = "autorizacao:pedidos:aprovar-protecao-de-dados";
    internal const string Administrar = "autorizacao:concessoes:administrar";
    internal const string Justificativa = "A coordenação do CEPS precisa analisar os pedidos de atendimento especializado.";

    internal static readonly byte[] Pdf = [.. "%PDF-1.7 documento de designacao de teste"u8];

    private static readonly Guid[] PerfisDeGovernanca =
        [PerfisDeSistema.GestorDeAcessosId, PerfisDeSistema.RepresentanteDoControladorId, PerfisDeSistema.GestorDeProtecaoDeDadosId];

    internal static readonly Persona Diogo = new("diogo.souza", "Diogo Bruno Filipe Souza", "diogo.bruno.souza@uniplus-test.local");
    internal static readonly Persona Isabella = new("isabella.figueiredo", "Isabella Priscila Figueiredo", "isabellapriscilafigueiredo@uniplus-test.local");
    internal static readonly Persona Marlene = new("marlene.martins", "Marlene Marcia Emily Martins", "marlenemarciamartins@uniplus-test.local");
    internal static readonly Persona Betina = new("betina.neves", "Betina Marina Valentina das Neves", "betina-dasneves81@uniplus-test.local");
    internal static readonly Persona Leandro = new("leandro.viana", "Leandro Caleb Viana", "leandro-viana84@uniplus-test.local");

    private protected PedidosDeConcessaoTestBase(MonolitoDaInstalacaoFixture fixture) => Fixture = fixture;

    private protected MonolitoDaInstalacaoFixture Fixture { get; }

    internal static Guid ContaIdDe(string username) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"persona:{username}"))[..16]);

    internal static Identidade IdentidadeDe(Persona p) => new(TestAuthHandler.DefaultIssuer, p.ContaId.ToString());

    /// <summary>O cliente HTTP do host sob teste; as suítes que sobem uma variação do host o redefinem.</summary>
    private protected virtual HttpClient NovoCliente() => Fixture.Factory.CreateClient();

    private protected HttpClient Cliente(Persona persona, string? email = null, string emailVerificado = "true", bool semJti = false)
    {
        HttpClient client = NovoCliente();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, persona.ContaId.ToString());
        client.DefaultRequestHeaders.Add(TestAuthHandler.NameHeader, persona.Nome);
        client.DefaultRequestHeaders.Add(TestAuthHandler.EmailHeader, email ?? persona.Email);
        client.DefaultRequestHeaders.Add(TestAuthHandler.EmailVerifiedHeader, emailVerificado);
        if (semJti)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.SemJtiHeader, "1");
        }

        return client;
    }

    /// <summary>
    /// O token só identifica a persona; as permissões vêm da concessão gravada, como em produção. As de aprovar a
    /// adequação funcional e administrar concessões vêm do perfil do gestor de acessos, e a de aprovar a proteção de
    /// dados, do perfil da proteção de dados.
    /// </summary>
    private protected async Task<HttpClient> ClienteComPermissoesAsync(Persona persona, params string[] permissoes)
    {
        await ConcederPermissoesDeGovernancaAsync(persona, permissoes);
        return await AceitesNoHostDeTeste.PrepararAsync(Cliente(persona));
    }

    private protected async Task<HttpClient> ClienteSemJtiAsync(Persona persona, params string[] permissoes)
    {
        await ConcederPermissoesDeGovernancaAsync(persona, permissoes);
        return await AceitesNoHostDeTeste.PrepararAsync(Cliente(persona), Cliente(persona, null, "true", true));
    }

    private async Task ConcederPermissoesDeGovernancaAsync(Persona persona, string[] permissoes)
    {
        string contaId = persona.ContaId.ToString();

        if (permissoes.Any(static p => p is AprovarFuncional or Administrar))
        {
            await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, contaId, TipoDeGovernanca.GestorDeAcessos, persona.Email);
        }

        if (permissoes.Contains(AprovarProtecaoDeDados))
        {
            await ConcessoesDeTeste.ConcederGovernancaAsync(Fixture.Factory.Services, contaId, TipoDeGovernanca.RepresentanteDoControlador, persona.Email);
        }
    }

    internal static async Task<HttpResponseMessage> EnviarAsync(HttpClient client, HttpMethod metodo, string url, object? corpo = null, string? chave = null)
    {
        using HttpRequestMessage request = new(metodo, new Uri(url, UriKind.Relative));
        if (corpo is not null)
        {
            request.Content = JsonContent.Create(corpo);
        }

        if (metodo != HttpMethod.Get)
        {
            request.Headers.Add("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        }

        return await client.SendAsync(request);
    }

    internal static async Task<JsonElement> LerAsync(HttpClient client, string url)
    {
        using HttpResponseMessage resposta = await client.GetAsync(new Uri(url, UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    internal static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        string texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, texto);
        return JsonDocument.Parse(texto).RootElement.Clone();
    }

    /// <summary>Confere a recusa pelo status e pelo código público do catálogo de erros.</summary>
    internal static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string motivo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        corpo.Should().Contain($"uniplus.autorizacao.pedido.{motivo}");
    }

    private protected async Task<Guid> CriarAsync(
        HttpClient solicitante, Guid perfilId, Guid? unidadeId, Persona? beneficiario, string justificativa = Justificativa)
    {
        using HttpResponseMessage resposta = await CriarBrutoAsync(solicitante, perfilId, unidadeId, beneficiario?.Email, justificativa);
        JsonElement corpo = await CorpoAsync(resposta, HttpStatusCode.Created);
        return corpo.GetProperty("id").GetGuid();
    }

    /// <summary>Cria o pedido como a tela: no perfil que exige o termo, apresenta a versão vigente.</summary>
    private protected async Task<HttpResponseMessage> CriarBrutoAsync(
        HttpClient solicitante, Guid perfilId, Guid? unidadeId, string? emailDoBeneficiario, string? justificativa = Justificativa, bool anexaraDocumento = false)
    {
        Guid? termoVersaoApresentadaId = await TermoNoHostDeTeste.ParaApresentarAsync(Fixture.Factory.Services, perfilId);

        return await EnviarAsync(
            solicitante, HttpMethod.Post, Rota,
            new { beneficiarioEmail = emailDoBeneficiario, perfilId, unidadeId, justificativa, anexaraDocumento, termoVersaoApresentadaId });
    }

    /// <summary>
    /// Revoga a concessão pelo endpoint, com o e-mail que confirma o beneficiário; o padrão é o que o apoio dos testes
    /// grava nas concessões semeadas.
    /// </summary>
    internal static Task<HttpResponseMessage> RevogarAsync(
        HttpClient cliente, Guid concessaoId, string motivo, string confirmacaoEmail = ConcessoesDeTeste.EmailDeTeste) =>
        EnviarAsync(cliente, HttpMethod.Post, $"/api/autorizacao/concessoes/{concessaoId}/revogacao", new { motivo, confirmacaoEmail });

    internal static async Task<Guid[]> ListarFilaAsync(HttpClient client, string fila, string? situacao = null)
    {
        string url = $"{Rota}?fila={fila}" + (situacao is null ? string.Empty : $"&situacao={situacao}");
        JsonElement pagina = await LerAsync(client, url);
        JsonElement itens = pagina.ValueKind == JsonValueKind.Array ? pagina : pagina.GetProperty("items");
        return [.. itens.EnumerateArray().Select(i => i.GetProperty("id").GetGuid())];
    }

    internal static async Task<string> SituacaoAsync(HttpClient client, Guid id) =>
        (await LerAsync(client, $"{Rota}/{id}")).GetProperty("situacao").GetProperty("codigo").GetString()!;

    internal static async Task<string[]> TiposDaTrilhaAsync(HttpClient client, Guid id)
    {
        JsonElement eventos = await LerAsync(client, $"{Rota}/{id}/trilha");
        return [.. eventos.EnumerateArray().Select(e => e.GetProperty("tipo").GetProperty("codigo").GetString()!)];
    }

    private protected async Task<Concessao[]> ConcessoesAsync(Persona beneficiario, Guid perfilId)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        string contaId = beneficiario.ContaId.ToString();
        return await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().Concessoes.AsNoTracking()
            .Where(c => c.BeneficiarioContaId == contaId && c.PerfilId == perfilId)
            .ToArrayAsync();
    }

    private protected async Task ResetarAsync()
    {
        await Fixture.ProvisionarBucketsAsync();
        await DescartarRevisoesAsync();
        await ExecutarSqlAsync("DELETE FROM autorizacao.itens_da_revisao");
        await ExecutarSqlAsync("DELETE FROM autorizacao.revisoes_de_acessos");
        await ExecutarSqlAsync("DELETE FROM autorizacao.leituras_do_anexo_do_pedido");
        await ExecutarSqlAsync("DELETE FROM autorizacao.decisoes_do_pedido");
        await ExecutarSqlAsync("DELETE FROM autorizacao.anexos_do_pedido");
        await TermoNoHostDeTeste.ReiniciarAsync(Fixture.Factory.Services);
        await ExecutarSqlAsync("DELETE FROM autorizacao.pedidos_de_concessao");
        await ApagarDadosDasConcessoesAsync();
        await ExecutarSqlAsync("DELETE FROM autorizacao.concessoes WHERE origem_tipo = 'PEDIDO' OR perfil_id = ANY({0})", PerfisDeGovernanca);
        await ExpirarVersoesVencidasDeTestesAnterioresAsync();
        Vigente = await TermoNoHostDeTeste.PublicarAsync(Fixture.Factory.Services, "versão do teste");
    }

    /// <summary>A versão do termo publicada pelo último <see cref="ResetarAsync"/>.</summary>
    private protected VersaoDoTermoDeConfidencialidade? Vigente { get; private set; }

    /// <summary>O beneficiário aceita o pedido apresentando a versão do termo que ele fixou, se fixou.</summary>
    private protected Task<HttpResponseMessage> AceitarAsync(HttpClient beneficiario, Guid pedidoId, string? chave = null) =>
        TermoNoHostDeTeste.AceitarAsync(Fixture.Factory.Services, beneficiario, pedidoId, chave);

    /// <summary>
    /// Leva ao fim do prazo, pela rotina real, as versões pendentes vencidas que um teste anterior deixou. Sem isso, a
    /// rotina de um teste que a dispara percorre também esses perfis antes do dele, e a espera dele pela trava passa a
    /// depender da ordem em que o banco os devolve.
    /// </summary>
    private async Task ExpirarVersoesVencidasDeTestesAnterioresAsync()
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ExpiracaoDasVersoesPendentes>().ExecutarAsync(CancellationToken.None);
    }

    /// <summary>Apaga as revisões das concessões, com as linhas, as decisões e as concessões que elas revogaram.</summary>
    private protected async Task DescartarRevisoesAsync()
    {
        await ExecutarSqlAsync("DELETE FROM autorizacao.decisoes_da_migracao");
        await ExecutarSqlAsync("DELETE FROM autorizacao.migracoes_da_concessao");
        await ApagarDadosDasConcessoesAsync();
        await ExecutarSqlAsync("DELETE FROM autorizacao.concessoes WHERE revogada_pela_revisao_id IS NOT NULL");
        await ExecutarSqlAsync("DELETE FROM autorizacao.envios_de_decisoes");
        await ExecutarSqlAsync("DELETE FROM autorizacao.revisoes_das_concessoes");
    }

    /// <summary>
    /// Apaga as providências, as liberações e as bases que apontam para as concessões, que as chaves estrangeiras não
    /// deixam para trás.
    /// </summary>
    private protected async Task ApagarDadosDasConcessoesAsync()
    {
        await ExecutarSqlAsync("DELETE FROM autorizacao.providencias");
        await ExecutarSqlAsync("DELETE FROM autorizacao.liberacoes_da_reclassificacao");
        await ExecutarSqlAsync("DELETE FROM autorizacao.bases_da_permissao_concedida");
    }

    private protected async Task ExecutarSqlAsync(string sql, params object[] parametros)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.ExecuteSqlRawAsync(sql, parametros);
    }

    /// <summary>Semeia um perfil comum com a versão em vigor, conferido contra o catálogo do host.</summary>
    private protected async Task<Guid> SemearPerfilAsync(string prefixo, params string[] permissoes)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        Perfil perfil = PerfisDeTeste.Vigente(
            $"{prefixo} {Guid.NewGuid():N}",
            "Perfil semeado pelo teste.",
            permissoes,
            scope.ServiceProvider.GetRequiredService<ICatalogoDePermissoesConsultavel>());
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.Perfis.Add(perfil);
        await db.SaveChangesAsync();
        return perfil.Id;
    }

    /// <summary>
    /// Põe em vigor uma versão nova do perfil com as permissões informadas, como a produção a trocaria: sob a trava do
    /// perfil, com os efeitos da troca sobre concessões e pedidos na mesma gravação. Devolve os avisos que a troca gerou.
    /// </summary>
    private protected async Task<IReadOnlyList<EnviarEmail>> TrocarComposicaoAsync(Guid perfilId, params string[] permissoes)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        await using IDbContextTransaction transacao = await scope.ServiceProvider
            .GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        IReadOnlyList<EnviarEmail> avisos = await TrocarComposicaoNoEscopoAsync(scope.ServiceProvider, perfilId, permissoes);
        await transacao.CommitAsync();

        return avisos;
    }

    /// <summary>A mesma troca, nos serviços do escopo informado, para quem a executa dentro de uma transação que ele controla.</summary>
    internal static async Task<IReadOnlyList<EnviarEmail>> TrocarComposicaoNoEscopoAsync(
        IServiceProvider servicos, Guid perfilId, string[] permissoes)
    {
        Perfil perfil = (await servicos.GetRequiredService<IPerfilRepository>().ObterParaEditarAsync(perfilId))!;
        EfeitosDaTrocaDeVigencia efeitos = servicos.GetRequiredService<EfeitosDaTrocaDeVigencia>();
        List<EnviarEmail> avisos = [];
        foreach (TrocaDeVigencia troca in PerfisDeTeste.Trocar(
            perfil, permissoes, servicos.GetRequiredService<ICatalogoDePermissoesConsultavel>()))
        {
            avisos.AddRange(await efeitos.AplicarAsync(perfil, troca, new Identidade(TestAuthHandler.DefaultIssuer, "diogo.souza"), CancellationToken.None));
        }

        await servicos.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();

        return avisos;
    }

    /// <summary>Reinicia o ambiente e semeia um perfil, sensível ou só interno, e uma unidade.</summary>
    private protected async Task<(Guid Perfil, Guid Unidade)> PerfilEUnidadeAsync(bool sensivel)
    {
        await ResetarAsync();
        Guid perfil = sensivel ? await SemearPerfilSensivelAsync() : await SemearPerfilInternoAsync();

        return (perfil, await SemearUnidadeAsync());
    }

    private protected Task<Guid> SemearPerfilInternoAsync() =>
        SemearPerfilAsync("Acompanhamento de números", "teste:inscricoes:operar");

    private protected Task<Guid> SemearPerfilSensivelAsync() =>
        SemearPerfilAsync("Análise de atendimento", "teste:atendimento:analisar");

    private protected async Task<Guid> SemearUnidadeAsync()
    {
        Unidade unidade = NovaUnidade(Guid.NewGuid().ToString("N")[..8]);

        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.Unidades.Add(unidade);
        await db.SaveChangesAsync();
        return unidade.Id;
    }

    private static Unidade NovaUnidade(string sufixo) =>
        Unidade.Criar(
            $"Centro de Estudos {sufixo}",
            new IdentificadoresDaUnidade($"ceps-{sufixo}", $"C{sufixo}".ToUpperInvariant(), $"PD{sufixo}".ToUpperInvariant(), null),
            CidadeDaUnidade.Nenhuma,
            new VigenciaDaUnidade(new DateOnly(2026, 1, 1), null),
            null,
            TipoUnidade.Centro,
            true).Value!;

    private protected async Task SemearConcessaoAsync(Persona beneficiario, Guid perfilId, EscopoDaConcessao escopo)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        IConcessaoRepository repositorio = scope.ServiceProvider.GetRequiredService<IConcessaoRepository>();
        Perfil perfil = (await repositorio.ObterParaConcederAsync(perfilId))!;
        Concessao concessao = ConcessaoBuilder.DoPerfil(perfil, scope.ServiceProvider.GetRequiredService<ICatalogoDePermissoesConsultavel>())
            .Para(IdentidadeDe(beneficiario)).NoEscopo(escopo)
            .ConcedidaPor(IdentidadeDe(Diogo)).Em(DateTimeOffset.UtcNow)
            .Construir();
        await repositorio.AdicionarAsync(concessao);
        await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        using HttpClient pessoa = Cliente(beneficiario);
        await AceitesNoHostDeTeste.RegistrarSePendenteAsync(pessoa);
    }

    /// <summary>Sobe o PDF pela URL de PUT assinada e devolve o ETag.</summary>
    internal static async Task<string> EnviarPdfAsync(Uri url)
    {
        using HttpClient http = new();
        using ByteArrayContent conteudo = new(Pdf);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        using HttpResponseMessage put = await http.PutAsync(url, conteudo);
        put.StatusCode.Should().Be(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        return put.Headers.ETag!.Tag;
    }

    /// <summary>Entrega à fila de resultados da Autorização o veredicto que o verificador publicaria.</summary>
    private protected async Task InjetarResultadoAsync(Guid arquivoId, VeredictoDaVerificacao veredicto)
    {
        bool verificado = veredicto == VeredictoDaVerificacao.Verificado;
        ResultadoDaVerificacaoDeArquivo resultado = new(
            arquivoId,
            veredicto,
            verificado ? MotivoDaRecusa.NaoSeAplica : MotivoDaRecusa.PdfComSenha,
            verificado ? new string('a', 64) : null,
            verificado ? Pdf.Length : null,
            verificado ? FormatoDoArquivo.Pdf : null);

        using IServiceScope scope = Fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>()
            .EndpointFor(FilasDaVerificacao.ResultadosAutorizacao).SendAsync(resultado);
    }

    internal static async Task AguardarAsync(Func<Task<bool>> condicao, string falha)
    {
        DateTime fim = DateTime.UtcNow.AddSeconds(45);
        while (DateTime.UtcNow < fim)
        {
            if (await condicao())
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        throw new TimeoutException(falha);
    }

    /// <summary>Anexa o PDF ao pedido e leva-o a "VERIFICADO" pelo caminho real: URL assinada, confirmação e fila.</summary>
    private protected async Task<Guid> AnexarVerificadoAsync(HttpClient solicitante, Guid pedidoId)
    {
        Guid anexoId = await AnexarEmVerificacaoAsync(solicitante, pedidoId);
        await InjetarResultadoAsync(anexoId, VeredictoDaVerificacao.Verificado);
        await AguardarAsync(
            async () => (await SituacaoDoAnexoAsync(solicitante, pedidoId, anexoId)) == "VERIFICADO",
            $"o anexo {anexoId} não chegou a verificado");
        return anexoId;
    }

    internal static async Task<Guid> AnexarEmVerificacaoAsync(HttpClient solicitante, Guid pedidoId)
    {
        using HttpResponseMessage envio = await EnviarAsync(solicitante, HttpMethod.Post, $"{Rota}/{pedidoId}/anexos", new { tamanhoDoPdf = Pdf.Length });
        JsonElement corpo = await CorpoAsync(envio, HttpStatusCode.Created);
        corpo.GetProperty("tipoDeMidia").GetString().Should().Be("application/pdf");
        Guid anexoId = corpo.GetProperty("id").GetGuid();
        string etag = await EnviarPdfAsync(new Uri(corpo.GetProperty("urlDeEnvio").GetString()!, UriKind.Absolute));

        using HttpResponseMessage confirmacao = await EnviarAsync(
            solicitante, HttpMethod.Post, $"{Rota}/{pedidoId}/anexos/{anexoId}/confirmacao", new { etag });
        (await CorpoAsync(confirmacao, HttpStatusCode.OK)).GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_VERIFICACAO");
        return anexoId;
    }

    internal static async Task<string> SituacaoDoAnexoAsync(HttpClient client, Guid pedidoId, Guid anexoId)
    {
        JsonElement pedido = await LerAsync(client, $"{Rota}/{pedidoId}");
        return pedido.GetProperty("anexos").EnumerateArray()
            .Single(a => a.GetProperty("id").GetGuid() == anexoId).GetProperty("situacao").GetProperty("codigo").GetString()!;
    }

    private protected async Task<JsonElement> AguardarAvisoAsync(Persona destinatario, Guid pedidoId, string assunto)
    {
        DateTime fim = DateTime.UtcNow.AddSeconds(45);
        while (DateTime.UtcNow < fim)
        {
            JsonElement[] mensagens = await MensagensAsync(destinatario, pedidoId);
            if (Array.Find(mensagens, m => FalaDe(m, assunto)) is { ValueKind: JsonValueKind.Object } mensagem)
            {
                return mensagem;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        throw new TimeoutException($"O aviso \"{assunto}\" do pedido {pedidoId} não chegou a {destinatario.Username}.");
    }

    private protected async Task<JsonElement[]> MensagensAsync(Persona destinatario, Guid pedidoId)
    {
        using HttpClient mailpit = new() { BaseAddress = Fixture.ApiDoMailpit };
        JsonElement lista = await mailpit.GetFromJsonAsync<JsonElement>("/api/v1/messages?limit=500");
        List<JsonElement> completas = [];
        foreach (JsonElement resumo in lista.GetProperty("messages").EnumerateArray().Where(r => EnviadaA(r, destinatario)))
        {
            JsonElement completa = await mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/message/{resumo.GetProperty("ID").GetString()}");
            if (completa.GetProperty("Text").GetString()!.Contains(pedidoId.ToString(), StringComparison.Ordinal))
            {
                completas.Add(completa);
            }
        }

        return [.. completas];
    }

    private static bool EnviadaA(JsonElement resumo, Persona destinatario) =>
        resumo.GetProperty("To").EnumerateArray().Any(t => string.Equals(
            t.GetProperty("Address").GetString(), destinatario.Email, StringComparison.OrdinalIgnoreCase));

    private static bool FalaDe(JsonElement mensagem, string assunto) =>
        mensagem.GetProperty("Subject").GetString()!.Contains(assunto, StringComparison.OrdinalIgnoreCase)
        || mensagem.GetProperty("Text").GetString()!.Contains(assunto, StringComparison.OrdinalIgnoreCase);

    private protected string LerLog()
    {
        if (!File.Exists(Fixture.ArquivoDeLog))
        {
            return string.Empty;
        }

        using FileStream arquivo = new(Fixture.ArquivoDeLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using StreamReader leitor = new(arquivo);
        return leitor.ReadToEnd();
    }

    internal sealed record Persona(string Username, string Nome, string Email)
    {
        public Guid ContaId { get; } = ContaIdDe(Username);
    }
}
