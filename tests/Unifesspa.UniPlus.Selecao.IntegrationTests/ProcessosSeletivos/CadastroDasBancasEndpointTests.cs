namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>O cadastro das bancas pelas rotas do host real, sobre a fase de um processo publicado.</summary>
[Collection(CascadingCollection.Name)]
public sealed class CadastroDasBancasEndpointTests(CascadingFixture fixture)
{
    private const string Erro = "uniplus.selecao.cadastro_de_bancas.";

    private static readonly object[] UmPeriodo =
        [new { numeroDaChamada = 1, iniciaEm = "2026-01-29T08:00:00-03:00", terminaEm = "2026-01-29T12:00:00-03:00" }];

    [Fact(DisplayName = "A banca cadastrada aparece ao lado das do edital, muda pela revisão recebida, encerra e continua na lista")]
    public async Task Cadastrar_Alterar_Encerrar()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);
        Guid nova = await CadastrarAsync(cenario, conta, new { nome = "Banca A", local = "Bloco 1", periodosDeTrabalho = UmPeriodo });
        JsonElement cadastrada = await BancaAsync(cenario, conta, nova);
        cadastrada.GetProperty("bancaDeOrigemId").GetGuid().Should().Be(cenario.PrimeiraDocumental);
        cadastrada.GetProperty("periodosDeTrabalho").EnumerateArray().Should().ContainSingle();

        await MudarONomeApagandoORestoAsync(cenario, conta, nova, cadastrada.GetProperty("etag").GetString());
        using HttpResponseMessage encerrada = await EncerrarAsync(cenario, conta, nova);

        encerrada.StatusCode.Should().Be(HttpStatusCode.NoContent, await encerrada.Content.ReadAsStringAsync());
        (await SituacaoAsync(cenario, conta, nova)).Should().Be("ENCERRADA");
    }

    private static async Task MudarONomeApagandoORestoAsync(CenarioDasFormasDeEncaminhamento cenario, string conta, Guid banca, string? revisao)
    {
        using HttpResponseMessage alterada = await AlterarAsync(cenario, conta, banca, new { nome = "Banca B" }, revisao);

        alterada.StatusCode.Should().Be(HttpStatusCode.NoContent, await alterada.Content.ReadAsStringAsync());
        JsonElement mudada = await BancaAsync(cenario, conta, banca);
        mudada.GetProperty("periodosDeTrabalho").EnumerateArray().Should().BeEmpty();
        (mudada.GetProperty("nome").GetString(), mudada.GetProperty("local").ValueKind, mudada.GetProperty("etag").GetString())
            .Should().Be(("Banca B", JsonValueKind.Null, alterada.Headers.ETag!.ToString()));
    }

    [Fact(DisplayName = "A banca do edital também muda, da revisão zero, e encerra")]
    public async Task BancaDoEdital_MudaEEncerra()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);

        using HttpResponseMessage alterada = await AlterarAsync(cenario, conta, cenario.SegundaDocumental, new { nome = "Banca do edital" }, "\"0\"");
        using HttpResponseMessage encerrada = await EncerrarAsync(cenario, conta, cenario.SegundaDocumental);

        new[] { alterada.StatusCode, encerrada.StatusCode }.Should().AllBeEquivalentTo(HttpStatusCode.NoContent);
        JsonElement banca = await BancaAsync(cenario, conta, cenario.SegundaDocumental);
        (banca.GetProperty("nome").GetString(), banca.GetProperty("bancaDeOrigemId").ValueKind).Should().Be(("Banca do edital", JsonValueKind.Null));
        (await SituacaoAsync(cenario, conta, cenario.SegundaDocumental)).Should().Be("ENCERRADA");
    }

    [Theory(DisplayName = "Cada recusa da mudança sai com o código do contrato, e nada é gravado")]
    [InlineData(null, "Banca A", 428, Erro + "revisao_nao_informada")]
    [InlineData("*", "Banca A", 428, Erro + "revisao_nao_informada")]
    [InlineData("sem-aspas", "Banca A", 400, "uniplus.selecao.precondicao_malformada")]
    [InlineData("\"7\"", "Banca A", 412, Erro + "desatualizado")]
    [InlineData("\"0\"", null, 422, Erro + "nome_obrigatorio")]
    public async Task Alterar_Recusada(string? ifMatch, string? nome, int status, string codigo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);

        using HttpResponseMessage resposta = await AlterarAsync(cenario, conta, cenario.PrimeiraDocumental, new { nome }, ifMatch);

        await ConferirRecusaAsync(resposta, status, codigo);
        (await CadastrosAsync(cenario)).Should().Be(0);
    }

    [Fact(DisplayName = "Quem só consulta as bancas recebe o não encontrado ao cadastrar")]
    public async Task Cadastrar_SoComConsulta_NaoEncontrada()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);

        using HttpResponseMessage resposta = await PostarAsync(cenario, conta, RotaDoCadastramento(cenario), new { nome = "Banca A" }, Guid.NewGuid());

        await ConferirRecusaAsync(resposta, 404, "uniplus.selecao.banca.nao_encontrada");
        (await CadastrosAsync(cenario)).Should().Be(0);
    }

    [Fact(DisplayName = "Repetir o cadastramento com a mesma chave devolve a mesma banca, sem cadastrar outra")]
    public async Task Cadastrar_MesmaChave_NaoRepete()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);
        Guid chave = Guid.NewGuid();

        using HttpResponseMessage primeira = await PostarAsync(cenario, conta, RotaDoCadastramento(cenario), new { nome = "Banca A" }, chave);
        using HttpResponseMessage segunda = await PostarAsync(cenario, conta, RotaDoCadastramento(cenario), new { nome = "Banca A" }, chave);

        new[] { primeira.StatusCode, segunda.StatusCode }.Should().AllBeEquivalentTo(HttpStatusCode.Created);
        (await segunda.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await CadastrosAsync(cenario)).Should().Be(1);
    }

    private static Task<HttpResponseMessage> DefinirParametrosInvalidosAsync(CenarioDasFormasDeEncaminhamento cenario, string conta) =>
        cenario.EnviarAsync(HttpMethod.Put, Rota(cenario, cenario.PrimeiraDocumental, "parametros-da-entrevista"), conta, static pedido =>
        {
            pedido.Headers.TryAddWithoutValidation("If-Match", "\"0\"");
            pedido.Content = JsonContent.Create(new
            {
                duracaoEmMinutos = 0,
                toleranciaDeAtrasoDaPessoaCandidataEmMinutos = -1,
                toleranciaDeAtrasoDaBancaEmMinutos = -1,
                antecedenciaMinimaDeAvisoEmHoras = -1,
            });
        });

    [Fact(DisplayName = "A análise sem entrevista e os parâmetros inválidos são recusados juntos, nesta ordem")]
    public async Task DefinirParametros_AnaliseSemEntrevista_AcumulaAsRecusas()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);

        using HttpResponseMessage resposta = await DefinirParametrosInvalidosAsync(cenario, conta);

        JsonElement corpo = await ConferirRecusaAsync(resposta, 422, Erro + "analise_sem_entrevista");
        corpo.GetProperty("errors").EnumerateArray().Select(static erro => erro.GetProperty("code").GetString())
            .Should().Equal(
                Erro + "analise_sem_entrevista", Erro + "duracao_da_entrevista_invalida",
                Erro + "tolerancia_de_atraso_invalida", Erro + "tolerancia_de_atraso_invalida", Erro + "antecedencia_minima_de_aviso_invalida");
    }

    [Fact(DisplayName = "A escolha da gravação aparece na lista e omiti-la apaga a escolha")]
    public async Task DefinirParametros_EscolhaDaGravacao_ApareceNaLista()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente, comBancaNaEtapa: true,
            declararNaBancaDaEtapa: banca => banca.DeclararSessaoELiberacao(
                SessaoDaBanca.Criar("PRESENCIAL", "Sala 3", null, "banca").Value!, null));
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);

        await DefinirEscolhaAsync(cenario, conta, new { duracaoEmMinutos = 20, discussaoGravada = false }, "\"0\"");
        (await AnaliseDaEtapaAsync(cenario, conta)).GetProperty("discussaoGravada").GetBoolean().Should().BeFalse();
        await DefinirEscolhaAsync(cenario, conta, new { duracaoEmMinutos = 20 }, "\"1\"");
        (await AnaliseDaEtapaAsync(cenario, conta)).GetProperty("discussaoGravada").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static async Task DefinirEscolhaAsync(CenarioDasFormasDeEncaminhamento cenario, string conta, object corpo, string revisao)
    {
        string rota = Rota(cenario, cenario.DaEtapa.BancaId, "parametros-da-entrevista")
            .Replace("/bancas/", $"/etapas/{cenario.DaEtapa.EtapaId}/bancas/", StringComparison.Ordinal);
        using HttpResponseMessage resposta = await cenario.EnviarAsync(HttpMethod.Put, rota, conta, pedido =>
        {
            pedido.Headers.TryAddWithoutValidation("If-Match", revisao);
            pedido.Content = JsonContent.Create(corpo);
        });
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> AnaliseDaEtapaAsync(CenarioDasFormasDeEncaminhamento cenario, string conta)
    {
        using HttpResponseMessage lista = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);
        return (await CorpoAsync(lista)).GetProperty("analises").EnumerateArray()
            .Single(analise => analise.GetProperty("bancaDeclaradaId").GetGuid() == cenario.DaEtapa.BancaId);
    }

    [Fact(DisplayName = "Copiar a composição leva as pessoas para a banca nova, por confirmar, e não muda a de origem")]
    public async Task Cadastrar_ComCopia_LevaAsPessoasPorConfirmar()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        contexto.Add(CenarioDeDesignacaoEmBanca.NovaDesignacao(cenario.SegundaDocumental, FuncaoNaBanca.Presidencia));
        await contexto.SaveChangesAsync();

        Guid nova = await CadastrarAsync(cenario, conta, new { nome = "Banca A", copiarComposicaoDe = cenario.SegundaDocumental });

        DesignacaoNaBanca[] designacoes = await contexto.Set<DesignacaoNaBanca>().AsNoTracking()
            .Where(designacao => designacao.BancaId == nova || designacao.BancaId == cenario.SegundaDocumental).ToArrayAsync();
        designacoes.Select(static designacao => designacao.BancaId).Should().BeEquivalentTo([nova, cenario.SegundaDocumental]);
        designacoes.Should().OnlyContain(static designacao => designacao.FuncaoNaBanca == FuncaoNaBanca.Presidencia
            && designacao.Pessoa.ContaId == "conta-teste" && designacao.DesignadaEm == null);
    }

    private async Task<(CenarioDasFormasDeEncaminhamento Cenario, string Conta)> CriarAsync(HttpClient cliente)
    {
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        return (cenario, await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar));
    }

    private static string Rota(CenarioDasFormasDeEncaminhamento cenario, Guid banca, string final) =>
        $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.FaseId}/bancas/{banca}/{final}";

    private static string RotaDoCadastramento(CenarioDasFormasDeEncaminhamento cenario) =>
        Rota(cenario, cenario.PrimeiraDocumental, "bancas-cadastradas");

    private static Task<HttpResponseMessage> PostarAsync(
        CenarioDasFormasDeEncaminhamento cenario, string conta, string rota, object? corpo, Guid chave) =>
        cenario.EnviarAsync(HttpMethod.Post, rota, conta, pedido =>
        {
            pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave.ToString());
            pedido.Content = corpo is null ? null : JsonContent.Create(corpo);
        });

    private static async Task<Guid> CadastrarAsync(CenarioDasFormasDeEncaminhamento cenario, string conta, object corpo)
    {
        using HttpResponseMessage resposta = await PostarAsync(cenario, conta, RotaDoCadastramento(cenario), corpo, Guid.NewGuid());
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return (await CorpoAsync(resposta)).GetProperty("bancaId").GetGuid();
    }

    private static Task<HttpResponseMessage> AlterarAsync(
        CenarioDasFormasDeEncaminhamento cenario, string conta, Guid banca, object corpo, string? ifMatch) =>
        cenario.EnviarAsync(HttpMethod.Put, Rota(cenario, banca, "cadastro"), conta, pedido =>
        {
            if (ifMatch is not null) pedido.Headers.TryAddWithoutValidation("If-Match", ifMatch);
            pedido.Content = JsonContent.Create(corpo);
        });

    private static Task<HttpResponseMessage> EncerrarAsync(CenarioDasFormasDeEncaminhamento cenario, string conta, Guid banca) =>
        PostarAsync(cenario, conta, Rota(cenario, banca, "encerramento"), corpo: null, Guid.NewGuid());

    private static async Task<JsonElement> BancaAsync(CenarioDasFormasDeEncaminhamento cenario, string conta, Guid banca)
    {
        using HttpResponseMessage lista = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);
        return (await CorpoAsync(lista)).GetProperty("analises").EnumerateArray()
            .SelectMany(static analise => analise.GetProperty("bancas").EnumerateArray())
            .Single(item => item.GetProperty("bancaId").GetGuid() == banca);
    }

    private static async Task<string?> SituacaoAsync(CenarioDasFormasDeEncaminhamento cenario, string conta, Guid banca) =>
        (await BancaAsync(cenario, conta, banca)).GetProperty("situacao").GetProperty("codigo").GetString();

    private static async Task<JsonElement> ConferirRecusaAsync(HttpResponseMessage resposta, int status, string codigo)
    {
        JsonElement corpo = await CorpoAsync(resposta);
        ((int)resposta.StatusCode).Should().Be(status, corpo.GetRawText());
        corpo.GetProperty("code").GetString().Should().Be(codigo);
        return corpo;
    }

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }

    private static async Task<int> CadastrosAsync(CenarioDasFormasDeEncaminhamento cenario)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        return await contexto.CadastrosDasBancas.CountAsync(cadastro => cadastro.ProcessoSeletivoId == cenario.ProcessoId);
    }
}
