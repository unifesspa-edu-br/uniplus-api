namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>A definição do modo de distribuição das pessoas, pela rota no host real e com a transação que o host confirma.</summary>
[Collection(CascadingCollection.Name)]
public sealed class DefinicaoDaFormaDeEncaminhamentoEndpointTests(CascadingFixture fixture)
{
    private const string Automatica = "AUTOMATICA";
    private const string Manual = "MANUAL";

    [Fact(DisplayName = "Definir grava quem, quando e o modo, responde como a consulta e não cria versão do edital")]
    public async Task Definir_GravaSemCriarVersao()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);
        string antes = await DocumentoPublicadoAsync(cenario);

        using HttpResponseMessage primeira = await DefinirAsync(cenario, conta, Manual, "\"0\"");
        using HttpResponseMessage segunda = await DefinirAsync(cenario, conta, Automatica, "\"1\"");
        using HttpResponseMessage repetida = await DefinirAsync(cenario, conta, Automatica, "\"2\"");

        new[] { primeira, segunda, repetida }.Select(static resposta => (resposta.StatusCode, resposta.Headers.ETag!.ToString(), resposta.Headers.CacheControl!.ToString()))
            .Should().Equal((HttpStatusCode.OK, "\"1\"", "no-store"), (HttpStatusCode.OK, "\"2\"", "no-store"), (HttpStatusCode.OK, "\"2\"", "no-store"));
        JsonElement forma = (await CorpoAsync(repetida)).RootElement;
        forma.GetProperty("mudancas").EnumerateArray().Select(static mudanca => mudanca.GetProperty("forma").GetProperty("codigo").GetString())
            .Should().Equal(Automatica, Manual);
        DefinicaoDaFormaDeEncaminhamento[] gravadas = await DefinicoesAsync(cenario);
        gravadas.Select(static definicao => (definicao.Numero, definicao.FormaAnterior, definicao.Forma, definicao.DefinidaPorNome)).Should().Equal(
            (1, null, FormaDeEncaminhamento.Manual, CenarioDasFormasDeEncaminhamento.NomeDeQuemDefine),
            (2, FormaDeEncaminhamento.Manual, FormaDeEncaminhamento.Automatica, CenarioDasFormasDeEncaminhamento.NomeDeQuemDefine));
        gravadas.Should().OnlyContain(definicao => definicao.DefinidaPorContaId == conta);
        (await DocumentoPublicadoAsync(cenario)).Should().Be(antes);
    }

    [Theory(DisplayName = "Cada recusa sai com o código e o texto do contrato, e nada é gravado")]
    [InlineData(null, "AUTOMATICA", 428, "uniplus.selecao.forma_de_encaminhamento.revisao_nao_informada")]
    [InlineData("*", "AUTOMATICA", 428, "uniplus.selecao.forma_de_encaminhamento.revisao_nao_informada")]
    [InlineData("sem-aspas", "AUTOMATICA", 400, "uniplus.selecao.precondicao_malformada")]
    [InlineData("\"0\"", "OUTRA", 422, "uniplus.selecao.forma_de_encaminhamento.invalida")]
    [InlineData("\"0\"", null, 422, "uniplus.selecao.forma_de_encaminhamento.invalida")]
    [InlineData("\"7\"", "AUTOMATICA", 412, "uniplus.selecao.forma_de_encaminhamento.desatualizada")]
    public async Task Definir_Recusada(string? ifMatch, string? forma, int status, string codigo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);

        using HttpResponseMessage resposta = await DefinirAsync(cenario, conta, forma, ifMatch);

        await ConferirRecusaAsync(resposta, status, codigo);
        (await DefinicoesAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca de recursos e o modo desconhecido são recusados juntos, nesta ordem")]
    public async Task Definir_AnaliseQueNaoAceitaEModoDesconhecido_AcumulaAsRecusas()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);

        using HttpResponseMessage resposta = await DefinirAsync(cenario, conta, "OUTRA", "\"0\"", cenario.BancaDeRecursos);

        using JsonDocument corpo = await ConferirRecusaAsync(resposta, 422, "uniplus.selecao.forma_de_encaminhamento.nao_se_aplica");
        corpo.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static erro => (erro.GetProperty("code").GetString(), erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null))
            .Should().Equal(
                ("uniplus.selecao.forma_de_encaminhamento.nao_se_aplica", null),
                ("uniplus.selecao.forma_de_encaminhamento.invalida", "formaDeEncaminhamento"));
    }

    [Fact(DisplayName = "Quem só consulta as bancas recebe o não encontrado, e a definição não é gravada")]
    public async Task Definir_SoComConsulta_NaoEncontrada()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);

        using HttpResponseMessage resposta = await DefinirAsync(cenario, conta, Automatica, "\"0\"");

        await ConferirRecusaAsync(resposta, 404, "uniplus.selecao.banca.nao_encontrada");
        (await DefinicoesAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Duas definições a partir da mesma leitura: uma grava e a outra recebe o modo que ficou em vigor")]
    public async Task Definir_Simultaneas_UmaGrava()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = EsperaPelaTravaNoHost.Derivar(fixture.Factory);
        using HttpClient cliente = host.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);

        HttpResponseMessage[] respostas = await Task.WhenAll(
            DefinirAsync(cenario, conta, Automatica, "\"0\""), DefinirAsync(cenario, conta, Automatica, "\"0\""));

        using HttpResponseMessage aceita = respostas.Single(static resposta => resposta.StatusCode == HttpStatusCode.OK);
        using HttpResponseMessage recusada = respostas.Single(static resposta => resposta.StatusCode != HttpStatusCode.OK);
        using JsonDocument corpo = await ConferirRecusaAsync(recusada, 412, "uniplus.selecao.forma_de_encaminhamento.desatualizada");
        corpo.RootElement.GetProperty("detail").GetString().Should().Be("O modo em vigor agora é «Automático». Recarregue a página antes de mudar.");
        (await DefinicoesAsync(cenario)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Com a banca bloqueada por outra operação além do limite, a definição responde que a espera se esgotou e nada grava")]
    public async Task Definir_BancaBloqueada_EsperaEsgotada()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(
            static construtor => EsperaPelaTravaNoHost.DefinirAEspera(construtor, RascunhosSemeadosParaTeste.EsperaCurta));
        using HttpClient cliente = host.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);
        await using UniPlusDbContext outra = cenario.CriarContexto();
        await using IDbContextTransaction transacao = await outra.Database.BeginTransactionAsync();
        await ApoioDasFormasDeEncaminhamento.Repositorio(outra, ApoioDoBloqueioDaBanca.EsperaMaxima)
            .TravarAsync(cenario.ProcessoId, cenario.PrimeiraDocumental, default);

        using HttpResponseMessage resposta = await DefinirAsync(cenario, conta, Automatica, "\"0\"");

        await ConferirRecusaAsync(resposta, 503, "uniplus.concorrencia.espera_esgotada");
        await transacao.RollbackAsync();
        (await DefinicoesAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Depois da retificação, o modo definido continua valendo na versão nova")]
    public async Task Retificacao_MantemOModo()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);
        using HttpResponseMessage definida = await DefinirAsync(cenario, conta, Automatica, "\"0\"");
        definida.StatusCode.Should().Be(HttpStatusCode.OK);

        await cenario.RetificarAsync();

        using HttpResponseMessage obtida = await cenario.ConsultarAsync(cenario.RotaDaForma(cenario.PrimeiraDocumental), conta);
        using JsonDocument corpo = await CorpoAsync(obtida);
        obtida.StatusCode.Should().Be(HttpStatusCode.OK);
        corpo.RootElement.GetProperty("forma").GetProperty("codigo").GetString().Should().Be(Automatica);
        (await VersoesAsync(cenario)).Should().Be(2);
    }

    [Fact(DisplayName = "A pré-análise, que tem uma só banca, aceita o modo automático")]
    public async Task Definir_PreAnaliseComUmaSoBanca_GravaOModo()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);

        using HttpResponseMessage definida = await DefinirAsync(cenario, conta, Automatica, "\"0\"", cenario.PreAnalise);

        definida.StatusCode.Should().Be(HttpStatusCode.OK);
        (await DefinicoesAsync(cenario)).Should().ContainSingle()
            .Which.Forma.Should().Be(FormaDeEncaminhamento.Automatica);
    }

    private async Task<(CenarioDasFormasDeEncaminhamento Cenario, string Conta)> CriarAsync(HttpClient cliente)
    {
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        return (cenario, await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar));
    }

    private static Task<HttpResponseMessage> DefinirAsync(
        CenarioDasFormasDeEncaminhamento cenario, string conta, string? forma, string? ifMatch, Guid? banca = null) =>
        cenario.EnviarAsync(HttpMethod.Put, cenario.RotaDaForma(banca ?? cenario.PrimeiraDocumental), conta, pedido =>
        {
            pedido.Content = JsonContent.Create(new { formaDeEncaminhamento = forma });
            if (ifMatch is not null)
            {
                pedido.Headers.TryAddWithoutValidation("If-Match", ifMatch);
            }
        });

    private static async Task<JsonDocument> ConferirRecusaAsync(HttpResponseMessage resposta, int status, string codigo)
    {
        JsonDocument corpo = await CorpoAsync(resposta);
        ((int)resposta.StatusCode).Should().Be(status, corpo.RootElement.GetRawText());
        corpo.RootElement.GetProperty("code").GetString().Should().Be(codigo);
        resposta.Headers.ETag.Should().BeNull();
        return corpo;
    }

    private static async Task<JsonDocument> CorpoAsync(HttpResponseMessage resposta) =>
        JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());

    private static async Task<DefinicaoDaFormaDeEncaminhamento[]> DefinicoesAsync(CenarioDasFormasDeEncaminhamento cenario)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        return await contexto.Set<DefinicaoDaFormaDeEncaminhamento>().AsNoTracking()
            .Where(definicao => definicao.ProcessoSeletivoId == cenario.ProcessoId).OrderBy(static definicao => definicao.Numero).ToArrayAsync();
    }

    private static async Task<int> VersoesAsync(CenarioDasFormasDeEncaminhamento cenario)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        return await contexto.Set<VersaoConfiguracao>().CountAsync(versao => versao.ProcessoSeletivoId == cenario.ProcessoId);
    }

    private static async Task<string> DocumentoPublicadoAsync(CenarioDasFormasDeEncaminhamento cenario)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        VersaoConfiguracao versao = await contexto.Set<VersaoConfiguracao>().AsNoTracking().SingleAsync(item => item.ProcessoSeletivoId == cenario.ProcessoId);
        return $"{versao.Id}:{versao.HashConfiguracao}";
    }
}
