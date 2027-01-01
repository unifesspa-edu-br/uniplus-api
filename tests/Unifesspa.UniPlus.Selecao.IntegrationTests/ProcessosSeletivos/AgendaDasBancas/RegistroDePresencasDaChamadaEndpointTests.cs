namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static AgendaPelaRotaDeTeste;

/// <summary>Registro conjunto de presenças pela API.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RegistroDePresencasDaChamadaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Fact]
    public async Task Registrar_SessaoSemIdentificador_RecusaCampoObrigatorio()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid Sessao, Guid Participacao) sessao = await SessaoAsync(agenda);
        await EntrarNaBancaAsync(agenda);
        using HttpResponseMessage resposta = await EnviarAsync(agenda, new
        {
            sessoes = new[] {
            new { versaoDaSessao = 1, registros = new[] { new { participacaoId = sessao.Participacao, situacao = "PRESENTE" } } } }
        });
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, HttpStatusCode.UnprocessableEntity, "uniplus.validacao.obrigatorio");
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        corpo.GetProperty("errors")[0].GetProperty("field").GetString().Should().Be("sessoes[0].sessaoId");
    }

    [Fact]
    public async Task Registrar_DuasSessoesValidas_GravaAmbas()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid Sessao, Guid Participacao) primeira = await SessaoAsync(agenda);
        (Guid Sessao, Guid Participacao) segunda = await SessaoAsync(agenda);
        await EntrarNaBancaAsync(agenda);
        using HttpResponseMessage resposta = await EnviarAsync(agenda, Pedido(primeira, segunda));
        JsonElement corpo = await AgendaPelaRotaDeTeste.CorpoAsync(resposta, HttpStatusCode.Created, "sessao-da-banca-gravada");
        corpo.EnumerateArray().Select(s => (s.GetProperty("id").GetGuid(), s.GetProperty("versaoDaSessao").GetInt32()))
            .Should().Equal((primeira.Sessao, 2), (segunda.Sessao, 2));
        resposta.Headers.ETag.Should().BeNull();
        (await QuantidadeAsync(agenda, primeira, segunda)).Should().Be(2);
    }

    [Fact]
    public async Task Registrar_RecusasEmDuasSessoes_NaoGravaEApontaPosicoes()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid Sessao, Guid Participacao) primeira = await SessaoAsync(agenda);
        (Guid Sessao, Guid Participacao) segunda = await SessaoAsync(agenda);
        await EntrarNaBancaAsync(agenda);
        using HttpResponseMessage resposta = await EnviarAsync(agenda, Pedido(primeira, segunda, "inválida"));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        corpo.GetProperty("errors").EnumerateArray().Select(e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()))
            .Should().Equal(("sessoes[0].registros[0].situacao", "uniplus.validacao.formato"), ("sessoes[1].registros[0].situacao", "uniplus.validacao.formato"));
        (await QuantidadeAsync(agenda, primeira, segunda)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_UmaSessaoRecusada_NaoGravaAOutra()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid Sessao, Guid Participacao) primeira = await SessaoAsync(agenda);
        (Guid Sessao, Guid Participacao) segunda = await SessaoAsync(agenda);
        await EntrarNaBancaAsync(agenda);
        using HttpResponseMessage resposta = await EnviarAsync(agenda,
            new { sessoes = new[] { Item(primeira), Item(segunda, situacao: "inválida") } });
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, HttpStatusCode.UnprocessableEntity, "uniplus.validacao.formato");
        (await QuantidadeAsync(agenda, primeira, segunda)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_VersaoDesatualizada_RecusaSemGravar()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid Sessao, Guid Participacao) primeira = await SessaoAsync(agenda);
        (Guid Sessao, Guid Participacao) segunda = await SessaoAsync(agenda);
        await EntrarNaBancaAsync(agenda);
        using HttpResponseMessage resposta = await EnviarAsync(agenda, new { sessoes = new[] { Item(primeira, 9), Item(segunda) } });
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.selecao.sessao_da_banca.alterada_por_outra_pessoa");
        (await QuantidadeAsync(agenda, primeira, segunda)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_SessaoDeOutraChamada_RecusaSemGravar()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid Sessao, Guid Participacao) primeira = await SessaoAsync(agenda);
        (ConvocacaoDaChamada convocacao, Guid chamadaId) = await agenda.NovaConvocacaoComChamadaAsync(2);
        Guid sessao = await agenda.AgendarAsync(convocacao.Id, chamadaId: chamadaId);
        Guid participacao = await agenda.Cenario.Contexto.ParticipantesDaSessao.AsNoTracking()
            .Where(p => p.SessaoId == sessao).Select(p => p.Id).SingleAsync();
        (Guid Sessao, Guid Participacao) segunda = (Sessao: sessao, Participacao: participacao);
        await EntrarNaBancaAsync(agenda);
        using HttpResponseMessage resposta = await EnviarAsync(agenda, Pedido(primeira, segunda));
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "uniplus.selecao.sessao_da_banca.nao_encontrada");
        (await QuantidadeAsync(agenda, primeira, segunda)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_QuemSoAgenda_RecusaSemGravar()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid Sessao, Guid Participacao) primeira = await SessaoAsync(agenda);
        (Guid Sessao, Guid Participacao) segunda = await SessaoAsync(agenda);
        using HttpResponseMessage resposta = await EnviarAsync(agenda, Pedido(primeira, segunda));
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "uniplus.selecao.processo_seletivo.nao_encontrado");
        (await QuantidadeAsync(agenda, primeira, segunda)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_MesmaChaveEMesmoCorpo_RepeteRespostaSemGravarNovamente()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid Sessao, Guid Participacao) primeira = await SessaoAsync(agenda);
        (Guid Sessao, Guid Participacao) segunda = await SessaoAsync(agenda);
        await EntrarNaBancaAsync(agenda);
        object pedido = Pedido(primeira, segunda);
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage original = await EnviarAsync(agenda, pedido, chave);
        using HttpResponseMessage repetida = await EnviarAsync(agenda, pedido, chave);
        original.StatusCode.Should().Be(HttpStatusCode.Created);
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        (await repetida.Content.ReadAsStringAsync()).Should().Be(await original.Content.ReadAsStringAsync());
        (await QuantidadeAsync(agenda, primeira, segunda)).Should().Be(2);
    }

    [Fact]
    public async Task Registrar_MaisDeCemSessoes_Recusa()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await EntrarNaBancaAsync(agenda);
        object pedido = new { sessoes = Enumerable.Range(0, 101).Select(_ => new { sessaoId = Guid.NewGuid(), versaoDaSessao = 1, registros = Array.Empty<object>() }) };
        using HttpResponseMessage resposta = await EnviarAsync(agenda, pedido);
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, HttpStatusCode.UnprocessableEntity, "uniplus.validacao.tamanho");
    }

    private static async Task<(Guid Sessao, Guid Participacao)> SessaoAsync(AgendaPelaRotaDeTeste agenda)
    {
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);
        Guid participacao = await agenda.Cenario.Contexto.ParticipantesDaSessao.AsNoTracking()
            .Where(p => p.SessaoId == sessao).Select(p => p.Id).SingleAsync();
        await AgendaDasBancasNoBancoDeTeste.ComecarAsync(agenda.Cenario.Contexto, sessao);
        return (sessao, participacao);
    }

    private static async Task EntrarNaBancaAsync(AgendaPelaRotaDeTeste agenda)
    {
        agenda.EntrarOutraPessoa();
        await agenda.ConcederPerfilAsync("Análise dos convocados");
        await agenda.DesignarAsync(FuncaoNaBanca.Presidencia);
    }

    private static object Item((Guid Sessao, Guid Participacao) sessao, int versao = 1, string situacao = "PRESENTE") => new
    {
        sessaoId = sessao.Sessao,
        versaoDaSessao = versao,
        registros = new[] { new { participacaoId = sessao.Participacao, situacao } },
    };

    private static object Pedido((Guid Sessao, Guid Participacao) primeira, (Guid Sessao, Guid Participacao) segunda, string situacao = "PRESENTE") =>
        new { sessoes = new[] { Item(primeira, situacao: situacao), Item(segunda, situacao: situacao) } };

    private static Task<HttpResponseMessage> EnviarAsync(AgendaPelaRotaDeTeste agenda, object pedido, string? chave = null, Guid? chamada = null) =>
        agenda.GravarAsync($"chamadas/{chamada ?? agenda.ChamadaId}/presencas", pedido, chave: chave);

    private static Task<int> QuantidadeAsync(AgendaPelaRotaDeTeste agenda, (Guid Sessao, Guid Participacao) primeira, (Guid Sessao, Guid Participacao) segunda) =>
        agenda.Cenario.Contexto.PresencasNaSessao.AsNoTracking().CountAsync(p => p.ParticipacaoId == primeira.Participacao || p.ParticipacaoId == segunda.Participacao);
}
