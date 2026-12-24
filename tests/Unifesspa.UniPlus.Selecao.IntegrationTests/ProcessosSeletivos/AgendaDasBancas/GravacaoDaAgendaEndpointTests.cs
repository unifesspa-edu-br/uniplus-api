namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static AgendaPelaRotaDeTeste;

/// <summary>As três gravações da agenda pela API: o que respondem, o que exigem e em que ordem recusam.</summary>
[Collection(CascadingCollection.Name)]
public sealed class GravacaoDaAgendaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    private const string Tipo = "sessao-da-banca-gravada";
    private static readonly string[] Mudancas = ["alteracoes", "participantes"];

    [Fact(DisplayName = "Marcar, incluir e alterar respondem 201 com o identificador, a versão e o ETag dela")]
    public async Task Gravar_AsTresEmSequencia_AvancamAVersao()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();
        Guid primeira = (await agenda.NovaConvocacaoAsync()).Id;
        Guid segunda = (await agenda.NovaConvocacaoAsync()).Id;

        using HttpResponseMessage marcada = await agenda.GravarAsync(Sessoes, agenda.PedidoDeSessao(primeira));
        Guid sessao = await ConferirGravadaAsync(marcada, 1);
        using HttpResponseMessage incluida = await agenda.GravarAsync($"{Sessoes}/{sessao}/participantes", Participantes(segunda), "\"1\"");
        using HttpResponseMessage alterada = await agenda.GravarAsync($"{Sessoes}/{sessao}/alteracoes", OutroLocal(), "\"2\"");

        (await ConferirGravadaAsync(incluida, 2)).Should().Be(sessao);
        (await ConferirGravadaAsync(alterada, 3)).Should().Be(sessao);
    }

    [Fact(DisplayName = "O mesmo pedido com a mesma chave devolve a mesma sessão, com o mesmo ETag")]
    public async Task Agendar_MesmaChave_RepeteAResposta()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();
        object pedido = agenda.PedidoDeSessao((await agenda.NovaConvocacaoAsync()).Id);
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage original = await agenda.GravarAsync(Sessoes, pedido, chave: chave);
        using HttpResponseMessage repetida = await agenda.GravarAsync(Sessoes, pedido, chave: chave);

        (await ConferirGravadaAsync(repetida, 1)).Should().Be(await ConferirGravadaAsync(original, 1));
        (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).GetArrayLength().Should().Be(1);
    }

    [Theory(DisplayName = "O If-Match malformado é 400, o ausente é 428 e o de outra versão é 412")]
    [InlineData("1", HttpStatusCode.BadRequest, "uniplus.selecao.precondicao_malformada")]
    [InlineData(null, HttpStatusCode.PreconditionRequired, "uniplus.selecao.sessao_da_banca.precondicao_requerida")]
    [InlineData("\"7\"", HttpStatusCode.PreconditionFailed, "uniplus.selecao.sessao_da_banca.precondicao_falhou")]
    public async Task Mudar_PrecondicaoRecusada_NaoMudaASessao(string? ifMatch, HttpStatusCode status, string codigo)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);
        Guid outra = (await agenda.NovaConvocacaoAsync()).Id;

        foreach (string mudanca in Mudancas)
        {
            object corpo = mudanca == "alteracoes" ? OutroLocal() : Participantes(outra);
            using HttpResponseMessage resposta = await agenda.GravarAsync($"{Sessoes}/{sessao}/{mudanca}", corpo, ifMatch);
            await ConferirRecusaAsync(resposta, status, codigo);
        }

        (await agenda.CorpoAsync(Sessoes, "sessao-da-banca"))[0].GetProperty("versaoDaSessao").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Agendar_SemChaveDeIdempotencia_Responde400()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();
        object pedido = agenda.PedidoDeSessao((await agenda.NovaConvocacaoAsync()).Id);

        using HttpResponseMessage resposta = await agenda.EnviarAsync(HttpMethod.Post, agenda.Rota(Sessoes), pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact(DisplayName = "O participante nulo ou sem convocação é recusado no lugar dele")]
    public async Task Agendar_ParticipanteNuloOuSemConvocacao_RecusaNoCampo()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();
        object?[] participantes = [new { convocacaoId = (await agenda.NovaConvocacaoAsync()).Id }, null];
        object pedido = new { chamadaId = agenda.ChamadaId, inicio = Inicio, termino = Inicio.AddHours(1), local = "Sala 3", participantes };

        using HttpResponseMessage resposta = await agenda.GravarAsync(Sessoes, pedido);

        JsonElement erro = (await ConferirRecusaAsync(resposta, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.sessao_da_banca.participante_fora_da_chamada"))
            .GetProperty("errors").EnumerateArray().Single();
        erro.GetProperty("field").GetString().Should().Be("participantes[1].convocacaoId");
    }

    [Fact]
    public async Task Mudar_SessaoInexistente_Responde404DaSessao()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();

        using HttpResponseMessage resposta = await agenda.GravarAsync($"{Sessoes}/{Guid.CreateVersion7()}/alteracoes", OutroLocal(), "\"1\"");

        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "uniplus.selecao.sessao_da_banca.nao_encontrada");
    }

    [Fact(DisplayName = "A gravação de quem agenda e indica fica no registro como agendamento, e não como indicação")]
    public async Task Agendar_QuemAgendaEIndica_RegistraAPermissaoDeAgendar()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();

        await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);

        (string Permissao, string Tipo, Guid? Id)[] registrados =
            [.. agenda.Registros.Select(static registro => (registro.Permissao, registro.ResourceTipo, registro.ResourceId))];
        registrados.Should().Contain((PermissaoSelecao.SessoesDaBancaAgendar.Codigo, ResourceTiposSelecao.BancaDaFase, (Guid?)agenda.Banca.BancaId));
        registrados.Select(static registrado => registrado.Permissao).Should().NotContain(PermissaoSelecao.BancasIndicar.Codigo);
    }

    private async Task<AgendaPelaRotaDeTeste> CriarComQuemAgendaAsync()
    {
        AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        return agenda;
    }

    private static object OutroLocal() => new { inicio = Inicio, termino = Inicio.AddHours(1), local = "Sala 4 do prédio de teste" };

    private static object Participantes(Guid convocacaoId) => new { participantes = new[] { new { convocacaoId } } };

    private static async Task<Guid> ConferirGravadaAsync(HttpResponseMessage resposta, int versao)
    {
        JsonElement gravada = await AgendaPelaRotaDeTeste.CorpoAsync(resposta, HttpStatusCode.Created, Tipo);
        resposta.Headers.ETag!.Tag.Should().Be($"\"{versao}\"");
        LeituraPelaRotaDeTeste.Campos(gravada).Should().Equal("id", "versaoDaSessao");
        gravada.GetProperty("versaoDaSessao").GetInt32().Should().Be(versao);
        return gravada.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(status, corpo.GetRawText());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        corpo.GetProperty("code").GetString().Should().Be(codigo);
        return corpo;
    }
}
