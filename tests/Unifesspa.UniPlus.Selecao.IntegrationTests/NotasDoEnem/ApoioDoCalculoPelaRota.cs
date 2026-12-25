namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// O processo pronto para calcular a classificação, com o envio ao INEP e a importação do retorno feitos pela API, o pedido de cálculo pela
/// rota e o que ficou gravado.
/// </summary>
internal sealed class ApoioDoCalculoPelaRota(CascadingFixture fixture)
{
    /// <summary>A conta que pede o cálculo.</summary>
    internal const string Marlene = "marlene.calculo";

    internal async Task<Cenario> PrepararComNotasAsync(bool desempataPorIdoso = false, bool consultaTambem = false, string[]? linhas = null)
    {
        Cenario cenario = await PrepararComNotasImportadasAsync(desempataPorIdoso, consultaTambem, linhas);
        await ConfirmarNoBancoAsync(cenario);
        return cenario;
    }

    internal async Task<Cenario> PrepararComPessoaSemResultadoAsync(bool comNotaAnterior)
    {
        Cenario cenario = await PrepararAsync();
        string primeira = ArquivoDoInepSintetico.Linha(Pessoas[0], 1);
        if (comNotaAnterior)
        {
            string segunda = ArquivoDoInepSintetico.Linha(Pessoas[1], 2, ["700", "700", "700", "700", "700"]);
            await ImportarLinhasAsync(cenario, primeira, segunda);
            await ImportarOutroEnvioAsync(cenario, primeira);
        }
        else await ImportarLinhasAsync(cenario, primeira);
        await ConfirmarNoBancoAsync(cenario);
        return cenario;
    }

    /// <summary>O processo com as notas importadas, ainda sem a confirmação do fim da importação.</summary>
    internal async Task<Cenario> PrepararComNotasImportadasAsync(bool desempataPorIdoso = false, bool consultaTambem = false, string[]? linhas = null)
    {
        Cenario cenario = await PrepararAsync(desempataPorIdoso: desempataPorIdoso);
        if (consultaTambem) await ConcederAsync(PermissaoSelecao.ClassificacaoConsultar);
        await ImportarLinhasAsync(cenario, linhas ?? LinhasComAsNotas());
        return cenario;
    }

    internal static string LinhaDaSegundaPessoa(string notaDeRedacao = "540") =>
        ArquivoDoInepSintetico.Linha(Pessoas[1], 2, ["500", "510", "520", "530", notaDeRedacao]);

    internal async Task ImportarLinhasAsync(Cenario cenario, params string[] linhas)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, ArquivoDoInepSintetico.Bytes(linhas));
        importacao.StatusCode.Should().Be(HttpStatusCode.Created, await importacao.Content.ReadAsStringAsync());
    }

    /// <summary>Gera outro envio ao INEP e recebe o mesmo arquivo de notas como retorno dele.</summary>
    internal Task ConsultarOInepDeNovoAsync(Cenario cenario) => ImportarOutroEnvioAsync(cenario, LinhasComAsNotas());

    internal async Task ImportarOutroEnvioAsync(Cenario cenario, params string[] linhas)
    {
        Guid envio = await cenario.GerarOutroEnvioAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage retorno = await ApoioDoRecebimentoDeRetornoDeTeste.ImportarNaParteAsync(
            cliente, cenario, ArquivoDoInepSintetico.Bytes(linhas), envio);
        retorno.StatusCode.Should().Be(HttpStatusCode.Created, await retorno.Content.ReadAsStringAsync());
    }

    // Direto no banco: a rota de confirmar tem os testes dela, e quem pede o cálculo só precisa que a confirmação exista.
    internal async Task ConfirmarNoBancoAsync(Cenario cenario)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OrigemDoAtoDaBanca origem = (await AtoDaBancaAsync(escopo.ServiceProvider, cenario.Processo.ProcessoId)).Origem;
        db.ConfirmacoesDaImportacaoDasNotas.Add(ConfirmacaoDaImportacaoDasNotas.Registrar(cenario.Processo.ProcessoId,
            cenario.Processo.EtapaDoEnemId, origem, new("conta-ficticia", null, DateTimeOffset.UtcNow), resumoDasEntradas: null));
        await db.SaveChangesAsync();
    }

    private static string[] LinhasComAsNotas() => [ArquivoDoInepSintetico.Linha(Pessoas[0], 1), LinhaDaSegundaPessoa()];

    internal async Task<Cenario> PrepararAsync(
        PermissaoSelecao permissao = PermissaoSelecao.ClassificacaoCalcular, bool desempataPorIdoso = false,
        DateTimeOffset? fimDasInscricoes = null, int[]? pessoas = null, Publicado? processo = null,
        IReadOnlyDictionary<int, string[]>? modalidades = null)
    {
        Publicado publicado = processo ?? await SemearEPublicarAsync(fixture, fimDasInscricoes, desempataPorIdoso: desempataPorIdoso);
        int[] inscritas = pessoas ?? [0, 1];
        Dictionary<int, Guid> inscricoes = await ImportacaoDeNotasDeTeste.InscreverAsync(fixture, publicado, inscritas, semSegundaOpcao: inscritas);
        foreach ((int pessoa, Guid inscricao) in inscricoes)
            await CompletarAsync(publicado, inscricao, modalidades?.GetValueOrDefault(pessoa));
        await ConcederAsync(permissao);
        return new(publicado, inscricoes, fixture);
    }

    /// <summary>Uma inscrição só, com duas linhas do INEP que o edital elimina.</summary>
    internal async Task<Cenario> PrepararComLinhasDoInepEliminadasAsync()
    {
        (Cenario cenario, _) = await ApoioDoConflito.PrepararConflitoAsync(fixture, comEliminacao: true, semSegundaOpcao: true, notaDaSegundaLinha: "200");
        await CompletarEConcederAsync(cenario.Processo, cenario.Inscricoes.Values, PermissaoSelecao.ClassificacaoCalcular);
        await ConfirmarNoBancoAsync(cenario);
        return cenario;
    }

    private async Task CompletarEConcederAsync(Publicado publicado, IEnumerable<Guid> inscricoes, PermissaoSelecao permissao)
    {
        foreach (Guid inscricao in inscricoes) await CompletarAsync(publicado, inscricao);
        await ConcederAsync(permissao);
    }

    private async Task ConcederAsync(PermissaoSelecao permissao)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, permissao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Marlene, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Cga.OrigemId));
    }

    // A inscrição semeada pela importação não tem nascimento nem comprovante, e é dele que a classificação lê as modalidades.
    private async Task CompletarAsync(Publicado publicado, Guid inscricao, string[]? modalidades = null)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoRecord gravada = await db.Inscricoes.AsNoTracking().SingleAsync(i => i.Id == inscricao);
        db.RespostasDaInscricao.Add(Nascimento(inscricao, await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao).Select(static p => p.Id).SingleAsync()));
        db.ComprovantesInscricao.Add(ComprovanteInscricao.Emitir(inscricao, gravada.NumeroInscricao!, gravada.CreatedAt,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(publicado.OfertaTecnologicaId, null), new Dictionary<string, JsonElement>(),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante(
                [.. (modalidades ?? ["AC"]).Select(static (codigo, indice) => new ModalidadeDeConcorrencia(codigo, ModalidadesNoCadastroDeTeste.NomeDe(codigo), indice + 1))], null)));
        await db.SaveChangesAsync();
    }

    internal static RespostaDaInscricaoRecord Nascimento(Guid inscricao, Guid preenchimento, DateOnly? data = null) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        PreenchimentoId = preenchimento,
        DadoCodigo = "DATA_NASCIMENTO",
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Data,
        ValorData = data ?? new DateOnly(2001, 2, 3),
    };

    internal static string RotaDosCalculos(Cenario cenario, Guid? item = null) =>
        $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/produtos-previstos/{item ?? HostComCalculoDeTeste.Resultado.Id}/calculos-da-classificacao";

    internal static Task<HttpResponseMessage> PedirAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, string? chave = null, Guid? item = null) =>
        EnviarAsync(host, HttpMethod.Post, RotaDosCalculos(cenario, item), Marlene, chave ?? Guid.NewGuid().ToString());

    internal static Task<HttpResponseMessage> ConsultarAsync(WebApplicationFactory<HostAssemblyMarker> host, string rota, string conta = Marlene) =>
        EnviarAsync(host, HttpMethod.Get, rota, conta, chave: null);

    private static async Task<HttpResponseMessage> EnviarAsync(
        WebApplicationFactory<HostAssemblyMarker> host, HttpMethod metodo, string rota, string conta, string? chave)
    {
        using HttpClient cliente = host.CreateClient();
        return await EnviarAsync(cliente, metodo, rota, conta, chave);
    }

    /// <summary>Envia como a conta dada, pelo cliente de quem chama.</summary>
    internal static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, HttpMethod metodo, string rota, string conta, string? chave)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.RelativeOrAbsolute));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        if (chave is not null) pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        return await cliente.SendAsync(pedido);
    }

    internal static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        using (resposta)
        {
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(esperado, corpo);
            using JsonDocument json = JsonDocument.Parse(corpo);
            return json.RootElement.Clone();
        }
    }

    /// <summary>Quem decide sobre o processo sem mudá-lo toma a trava dele agora; se alguém a impede, falha em vez de esperar.</summary>
    internal async Task TravarParaLeituraSemEsperarAsync(Cenario cenario)
    {
        await using TransacaoDoRepositorio transacao = await TransacaoDoRepositorio.IniciarAsync(fixture.Factory.Services, RascunhosSemeadosParaTeste.EsperaCurta);
        await transacao.Processos.TravarParaLeituraAsync(cenario.Processo.ProcessoId);
    }

    internal static async Task DeveSerEsperaEsgotadaAsync(HttpResponseMessage resposta)
    {
        JsonElement recusa = await CorpoAsync(resposta, HttpStatusCode.ServiceUnavailable);
        recusa.GetProperty("code").GetString().Should().Be("uniplus.concorrencia.espera_esgotada");
    }

    internal async Task<T> NoBancoAsync<T>(Func<UniPlusDbContext, Task<T>> ler)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await ler(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>());
    }

    /// <returns>O número que a inscrição tinha.</returns>
    internal Task<string> RenumerarAsync(Guid id, string numero) => NoBancoAsync(async db =>
    {
        string anterior = await db.Inscricoes.Where(inscricao => inscricao.Id == id).Select(static inscricao => inscricao.NumeroInscricao!).SingleAsync();
        await db.Inscricoes.Where(inscricao => inscricao.Id == id).ExecuteUpdateAsync(s => s.SetProperty(static inscricao => inscricao.NumeroInscricao, numero));
        return anterior;
    });

    internal Task<List<CalculoDaClassificacao>> GravadosAsync(Cenario cenario) => NoBancoAsync(db => db.CalculosDaClassificacao.AsNoTracking()
        .Include(static calculo => calculo.Inscricoes).Where(calculo => calculo.ProcessoSeletivoId == cenario.Processo.ProcessoId)
        .OrderBy(static calculo => calculo.NumeroDoCalculo).ToListAsync());

    internal Task<List<EdicaoComparadaNaNota>> EdicoesComparadasAsync(Cenario cenario) => NoBancoAsync(db => db.Set<EdicaoComparadaNaNota>().AsNoTracking()
        .Include(static edicao => edicao.Eliminacoes).Where(edicao => cenario.Inscricoes.Values.Contains(edicao.InscricaoId)).ToListAsync());

    internal Task<int> FaixasEtariasAsync(Cenario cenario) => NoBancoAsync(db => db.RespostasDaInscricao
        .CountAsync(resposta => cenario.Inscricoes.Values.Contains(resposta.InscricaoId) && resposta.DadoCodigo == "FAIXA_ETARIA"));

    internal Task<Dictionary<Guid, int>> RevisoesAsync(Cenario cenario) => NoBancoAsync(db => db.Inscricoes
        .Where(inscricao => cenario.Inscricoes.Values.Contains(inscricao.Id)).ToDictionaryAsync(static inscricao => inscricao.Id, static inscricao => inscricao.Revisao));

    /// <summary>Avança a revisão noutra transação, já confirmada; se alguém retém a inscrição, falha em vez de esperar.</summary>
    internal Task<int> AvancarRevisaoSemEsperarAsync(Guid id) => NoBancoAsync(async db =>
    {
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('lock_timeout', '300ms', true)");
        int alteradas = await db.Inscricoes.Where(inscricao => inscricao.Id == id)
            .ExecuteUpdateAsync(static s => s.SetProperty(static inscricao => inscricao.Revisao, static inscricao => inscricao.Revisao + 1));
        await transacao.CommitAsync();
        return alteradas;
    });
}
