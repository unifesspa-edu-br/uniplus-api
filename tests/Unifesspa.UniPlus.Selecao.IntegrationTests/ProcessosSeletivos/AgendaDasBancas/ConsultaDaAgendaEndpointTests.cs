namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static AgendaPelaRotaDeTeste;

/// <summary>O que cada consulta da agenda devolve, em que ordem, e o que fica no registro de acesso.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ConsultaDaAgendaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Fact]
    public async Task Sessoes_QuemAgenda_VeAsAcoesENuncaOsLinksNemDadoDaPessoa()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, porVideoconferencia: true);
        (ConvocacaoDaChamada convocacao, Guid id) = await AgendarComLinksAsync(agenda);
        await agenda.ConcederAsync(PermissaoSelecao.BancasIndicar);

        JsonElement sessao = (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).EnumerateArray().Single();

        LeituraPelaRotaDeTeste.Campos(sessao).Should().BeEquivalentTo("id", "chamadaId", "versaoDaSessao", "inicio", "termino", "forma",
            "linkDaEntrevistaInformado", "linkDaDiscussaoInformado", "precisaRemarcar", "participantes", "acoes");
        (sessao.GetProperty("id").GetGuid(), sessao.GetProperty("versaoDaSessao").GetInt32()).Should().Be((id, 1));
        LeituraPelaRotaDeTeste.Campos(sessao.GetProperty("acoes")).Should()
            .Equal("alterarDados", "alterarHorario", "incluirParticipantes", "passarParticipantes");
        (sessao.GetProperty("linkDaEntrevistaInformado").GetBoolean(), sessao.GetProperty("linkDaDiscussaoInformado").GetBoolean()).Should().Be((true, true));
        await ConferirParticipanteSemNomeAsync(agenda, sessao, convocacao);
        sessao.GetRawText().Should().NotContain("example.org").And.NotContain(convocacao.InscricaoId.ToString());
    }

    [Fact]
    public async Task Sessoes_QuemSoConsulta_NaoRecebeAcoes()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);
        agenda.EntrarOutraPessoa();
        await agenda.HabilitarParaConsultarAsync();

        JsonElement sessao = (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).EnumerateArray().Single();

        LeituraPelaRotaDeTeste.Campos(sessao).Should().BeEquivalentTo("id", "chamadaId", "versaoDaSessao", "inicio", "termino", "forma",
            "local", "precisaRemarcar", "participantes");
    }

    [Fact(DisplayName = "As sessões saem por início, em páginas que continuam pelo cursor, e a chamada restringe a lista")]
    public async Task Sessoes_PaginaDeUma_ContinuaPeloCursorNaOrdemDoInicio()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        Guid depois = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, inicio: Inicio.AddDays(1));
        Guid antes = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);

        using HttpResponseMessage primeira = await agenda.ObterAsync($"{Sessoes}?limit=1&chamadaId={agenda.ChamadaId}");
        using HttpResponseMessage segunda = await agenda.ObterAsync(Sessoes + ProximaPagina(primeira).Query);

        Ids(await AssuncaoPelaRotaDeTeste.CorpoAsync(primeira), "id").Should().Equal(antes);
        Ids(await AssuncaoPelaRotaDeTeste.CorpoAsync(segunda), "id").Should().Equal(depois);
        (await agenda.CorpoAsync($"{Sessoes}?chamadaId={Guid.CreateVersion7()}", "sessao-da-banca")).GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "Quem está sem sessão sai por número da inscrição e deixa a lista ao ser agendado")]
    public async Task ConvocacoesSemSessao_PessoaAgendada_SaiDaLista()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        ConvocacaoDaChamada[] convocacoes = [await agenda.NovaConvocacaoAsync(), await agenda.NovaConvocacaoAsync(), await agenda.NovaConvocacaoAsync()];
        await agenda.AgendarAsync(convocacoes[0].Id);

        JsonElement[] semSessao = await SemSessaoEmDuasPaginasAsync(agenda);

        semSessao.Select(item => item.GetProperty("convocacaoId").GetGuid()).Should().BeEquivalentTo([convocacoes[1].Id, convocacoes[2].Id]);
        semSessao.Select(item => item.GetProperty("numeroInscricao").GetString()!).Should().BeInAscendingOrder(StringComparer.Ordinal);
        semSessao.Should().AllSatisfy(item => LeituraPelaRotaDeTeste.Campos(item).Should().Equal("convocacaoId", "chamadaId", "numeroInscricao"));
    }

    [Fact(DisplayName = "Cada inscrição exibida fica no registro, pela permissão usada, sem o número dela")]
    public async Task Listas_InscricoesExibidas_FicamNoRegistroSemONumero()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        ConvocacaoDaChamada comSessao = await agenda.NovaConvocacaoAsync();
        ConvocacaoDaChamada semSessao = await agenda.NovaConvocacaoAsync();
        await agenda.AgendarAsync(comSessao.Id);

        await agenda.CorpoAsync(Sessoes, "sessao-da-banca");
        await agenda.CorpoAsync(SemSessao, "convocacao-sem-sessao-da-banca");

        string indicar = PermissaoSelecao.BancasIndicar.Codigo;
        RegistroDecisaoAcesso[] deInscricao = [.. agenda.Registros.Where(static registro => registro.ResourceTipo == ResourceTiposSelecao.Inscricao)];
        deInscricao.Select(static registro => (registro.InscricaoId, registro.Permissao)).Should()
            .Equal((comSessao.InscricaoId, indicar), (semSessao.InscricaoId, indicar));
        JsonSerializer.Serialize(deInscricao).Should().NotContain(await NumeroAsync(agenda, comSessao)).And.NotContain(await NumeroAsync(agenda, semSessao));
    }

    [Fact]
    public async Task Links_QuemEstaDesignado_RecebeOsDoisComRegistroDaSessao()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, porVideoconferencia: true);
        await agenda.HabilitarParaConsultarAsync();
        (_, Guid sessao) = await AgendarComLinksAsync(agenda);

        JsonElement links = await agenda.CorpoAsync($"{Sessoes}/{sessao}/links", "links-da-sessao-da-banca");

        links.GetProperty("linkDaEntrevista").GetString().Should().Be(LinkDaEntrevista);
        links.GetProperty("linkDaDiscussao").GetString().Should().Be(LinkDaDiscussao);
        string consultar = PermissaoSelecao.SessoesDaBancaConsultar.Codigo;
        agenda.Registros.Should().ContainSingle(registro => registro.ResourceTipo == ResourceTiposSelecao.SessaoDaBanca && registro.ResourceId == sessao
            && registro.Permissao == consultar);
    }

    [Fact]
    public async Task Links_SessaoInexistente_Responde404DaSessao()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.HabilitarParaConsultarAsync();

        using HttpResponseMessage resposta = await agenda.ObterAsync($"{Sessoes}/{Guid.CreateVersion7()}/links");

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.selecao.sessao_da_banca.nao_encontrada");
    }

    [Fact]
    public async Task Resumo_BancaComConvocacoes_TrazAChamadaComAFormaEOPrimeiroDia()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        await agenda.NovaConvocacaoAsync();
        await agenda.NovaConvocacaoAsync();

        JsonElement chamada = (await agenda.CorpoAsync(Resumo, "resumo-das-sessoes-da-banca")).GetProperty("chamadas").EnumerateArray().Single();

        LeituraPelaRotaDeTeste.Campos(chamada).Should().Equal("id", "numero", "formaDaSessao", "primeiroDiaPermitido", "motivosDaFalta");
        chamada.GetProperty("id").GetGuid().Should().Be(agenda.ChamadaId);
        chamada.GetProperty("formaDaSessao").GetProperty("codigo").GetString().Should().Be("PRESENCIAL");
        chamada.GetProperty("primeiroDiaPermitido").GetString().Should().MatchRegex(@"^\d{4}-\d{2}-\d{2}$");
    }

    [Fact]
    public async Task Capacidades_QuemAgendaEIndica_VeABancaSemPoderAbrirOsLinks()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);

        JsonElement banca = (await agenda.BancasComSessoesAsync()).Single();

        banca.GetProperty("bancaId").GetGuid().Should().Be(agenda.Banca.BancaId);
        (banca.GetProperty("podeAgendar").GetBoolean(), banca.GetProperty("podeAbrirLinks").GetBoolean()).Should().Be((true, false));
    }

    private static async Task<(ConvocacaoDaChamada Convocacao, Guid Sessao)> AgendarComLinksAsync(AgendaPelaRotaDeTeste agenda)
    {
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        Guid sessao = await agenda.AgendarAsync(convocacao.Id, porVideoconferencia: true);
        await agenda.GravarLinksAsync(sessao);
        return (convocacao, sessao);
    }

    private static async Task ConferirParticipanteSemNomeAsync(AgendaPelaRotaDeTeste agenda, JsonElement sessao, ConvocacaoDaChamada convocacao)
    {
        JsonElement participante = sessao.GetProperty("participantes").EnumerateArray().Single();
        LeituraPelaRotaDeTeste.Campos(participante).Should().Equal("participacaoId", "convocacaoId", "numeroInscricao", "remarcar");
        participante.GetProperty("numeroInscricao").GetString().Should().Be(await NumeroAsync(agenda, convocacao));
    }

    private static async Task<JsonElement[]> SemSessaoEmDuasPaginasAsync(AgendaPelaRotaDeTeste agenda)
    {
        using HttpResponseMessage primeira = await agenda.ObterAsync($"{SemSessao}?limit=1");
        using HttpResponseMessage segunda = await agenda.ObterAsync(SemSessao + ProximaPagina(primeira).Query);
        return
        [
            .. (await AssuncaoPelaRotaDeTeste.CorpoAsync(primeira)).EnumerateArray(),
            .. (await AssuncaoPelaRotaDeTeste.CorpoAsync(segunda)).EnumerateArray(),
        ];
    }

    private static async Task<string> NumeroAsync(AgendaPelaRotaDeTeste agenda, ConvocacaoDaChamada convocacao) =>
        (await agenda.Cenario.Contexto.Inscricoes.AsNoTracking().SingleAsync(inscricao => inscricao.Id == convocacao.InscricaoId)).NumeroInscricao!;

    private static Guid[] Ids(JsonElement lista, string campo) => [.. lista.EnumerateArray().Select(item => item.GetProperty(campo).GetGuid())];

    private static Uri ProximaPagina(HttpResponseMessage resposta)
    {
        string proxima = string.Join(",", resposta.Headers.GetValues("Link")).Split(',').Select(static parte => parte.Trim())
            .Single(static parte => parte.EndsWith("rel=\"next\"", StringComparison.Ordinal));
        int inicio = proxima.IndexOf('<', StringComparison.Ordinal) + 1;
        return new Uri(proxima[inicio..proxima.IndexOf('>', StringComparison.Ordinal)], UriKind.Absolute);
    }
}
