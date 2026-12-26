namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static AgendaPelaRotaDeTeste;

/// <summary>As recusas que valem para as rotas da agenda: formato pedido, página, identidade, registro de acesso e conflito.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RecusasDaAgendaPelaRotaTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    private const string VersaoQueNaoExiste = "application/vnd.uniplus.sessao-da-banca.v9+json";
    private static readonly string[] Listas = [Sessoes, SemSessao];

    public static TheoryData<string> Gravacoes => new()
    {
        Sessoes,
        $"{Sessoes}/{Guid.CreateVersion7()}/alteracoes",
        $"{Sessoes}/{Guid.CreateVersion7()}/participantes",
        $"{Sessoes}/{Guid.CreateVersion7()}/presencas",
    };

    [Fact(DisplayName = "As consultas da banca recusam com 406 a versão de formato que não existe")]
    public async Task Consultar_VersaoDeFormatoInexistente_Responde406()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        await agenda.HabilitarParaConsultarAsync();
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);

        foreach (string caminho in new[] { Resumo, Sessoes, SemSessao, $"{Sessoes}/{sessao}/links" })
        {
            using HttpResponseMessage resposta = await agenda.EnviarAsync(HttpMethod.Get, agenda.Rota(caminho),
                completar: static pedido => pedido.Headers.Accept.ParseAdd(VersaoQueNaoExiste));

            resposta.StatusCode.Should().Be(HttpStatusCode.NotAcceptable, caminho);
        }
    }

    [Fact(DisplayName = "O cursor expirado é recusado com 410 nas duas listas")]
    public async Task Listar_CursorExpirado_Responde410()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();
        string cursor = Uri.EscapeDataString(await CursorExpiradoAsync(agenda));

        foreach (string lista in Listas)
        {
            using HttpResponseMessage resposta = await agenda.ObterAsync($"{lista}?cursor={cursor}");

            await RecusaDeCursor.Expirada.ConferirAsync(resposta);
        }
    }

    [Theory(DisplayName = "O tamanho de página e a direção fora do aceito são recusados com 422")]
    [InlineData("limit=0", "uniplus.cursor.limit_invalido")]
    [InlineData("limit=101", "uniplus.cursor.limit_invalido")]
    [InlineData("direction=lado", "uniplus.cursor.direcao_invalida")]
    public async Task Listar_PaginaInvalida_Responde422(string consulta, string codigo)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();

        foreach (string lista in Listas)
        {
            using HttpResponseMessage resposta = await agenda.ObterAsync($"{lista}?{consulta}");

            await ConferirRecusaAsync(resposta, HttpStatusCode.UnprocessableEntity, codigo);
        }
    }

    [Theory]
    [MemberData(nameof(Gravacoes))]
    public async Task Gravar_SemIdentidade_Responde401(string caminho)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);

        using HttpResponseMessage resposta = await agenda.EnviarAsync(
            HttpMethod.Post, agenda.Rota(caminho), agenda.PedidoDeSessao(Guid.CreateVersion7()), autenticada: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory(DisplayName = "Com o registro de acesso fora do ar, a gravação responde 503 e nada é gravado")]
    [MemberData(nameof(Gravacoes))]
    public async Task Gravar_RegistroForaDoAr_Responde503SemGravar(string caminho)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, registroForaDoAr: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.SessoesDaBancaRegistrarPresenca);
        await agenda.DesignarAsync(FuncaoNaBanca.Presidencia);
        Guid convocacao = (await agenda.NovaConvocacaoAsync()).Id;

        using HttpResponseMessage resposta = await agenda.GravarAsync(caminho, agenda.PedidoDeSessao(convocacao), "\"1\"");

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain(convocacao.ToString());
        (await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking()
            .CountAsync(sessao => sessao.ProcessoSeletivoId == agenda.Cenario.ProcessoId)).Should().Be(0);
    }

    [Fact(DisplayName = "Quem já tem sessão e é marcado sem citar a participação é recusado com 409, ao marcar e ao incluir")]
    public async Task Gravar_ParticipacaoNaoCitada_Responde409()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();
        Guid comSessao = (await agenda.NovaConvocacaoAsync()).Id;
        await agenda.AgendarAsync(comSessao);
        Guid outra = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);

        using HttpResponseMessage marcada = await agenda.GravarAsync(Sessoes, agenda.PedidoDeSessao(comSessao));
        using HttpResponseMessage incluida = await agenda.GravarAsync($"{Sessoes}/{outra}/participantes", Participantes(comSessao), "\"1\"");

        foreach (HttpResponseMessage resposta in new[] { marcada, incluida })
        {
            JsonElement corpo = await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.selecao.sessao_da_banca.participacao_mudou");
            corpo.GetProperty("errors").EnumerateArray().Single().GetProperty("field").GetString()
                .Should().Be("participantes[0].participacaoAnteriorId");
        }
    }

    [Fact(DisplayName = "A sessão que já começou não muda de local nem recebe pessoas: 409")]
    public async Task Mudar_SessaoEmAndamento_Responde409()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync();
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);
        Guid outra = (await agenda.NovaConvocacaoAsync()).Id;
        await AgendaDasBancasNoBancoDeTeste.ComecarAsync(agenda.Cenario.Contexto, sessao);

        using HttpResponseMessage alterada = await agenda.GravarAsync(
            $"{Sessoes}/{sessao}/alteracoes", new { inicio = Inicio, termino = Inicio.AddHours(1), local = "Sala 4" }, "\"1\"");
        using HttpResponseMessage incluida = await agenda.GravarAsync($"{Sessoes}/{sessao}/participantes", Participantes(outra), "\"1\"");

        await ConferirRecusaAsync(alterada, HttpStatusCode.Conflict, "uniplus.selecao.sessao_da_banca.ja_iniciada");
        await ConferirRecusaAsync(incluida, HttpStatusCode.Conflict, "uniplus.selecao.sessao_da_banca.ja_iniciada");
    }

    private async Task<AgendaPelaRotaDeTeste> CriarComQuemAgendaAsync()
    {
        AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        return agenda;
    }

    private static object Participantes(Guid convocacaoId) => new { participantes = new[] { new { convocacaoId } } };

    // Vencido em qualquer relógio; a expiração é conferida antes da coleção a que o cursor pertence.
    private static async Task<string> CursorExpiradoAsync(AgendaPelaRotaDeTeste agenda)
    {
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        CursorPayload vencido = new(Guid.CreateVersion7().ToString(), 20, "sessoes-da-banca", DateTimeOffset.UnixEpoch,
            PaginationDirection.Next, SortKey: "chave");
        return await escopo.ServiceProvider.GetRequiredService<CursorEncoder>().EncodeAsync(vencido);
    }

    private static async Task<JsonElement> ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(status, corpo.GetRawText());
        corpo.GetProperty("code").GetString().Should().Be(codigo);
        return corpo;
    }
}
