namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

[Collection(CascadingCollection.Name)]
public sealed class BancaCompletaNoHorarioEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Fact]
    public async Task Agendar_BancaSemPessoasEDepoisCompleta_RecusaEAceita()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture, bancaVazia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        object pedido = agenda.PedidoDeSessao((await agenda.NovaConvocacaoAsync()).Id);
        using HttpResponseMessage recusada = await agenda.GravarAsync(AgendaPelaRotaDeTeste.Sessoes, pedido);
        await ConferirRecusaAsync(recusada);
        await AgendaDasBancasNoBancoDeTeste.CompletarBancaAsync(agenda.Cenario, agenda.Banca);
        using HttpResponseMessage aceita = await agenda.GravarAsync(AgendaPelaRotaDeTeste.Sessoes, pedido);
        aceita.StatusCode.Should().Be(HttpStatusCode.Created, await aceita.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Alterar_HorarioDepoisDoFimDaDesignacao_RecusaNoInicio()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarVaziaAsync();
        await DesignarAteAsync(agenda, AgendaPelaRotaDeTeste.Inicio.AddHours(2));
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);
        DateTimeOffset inicio = AgendaPelaRotaDeTeste.Inicio.AddHours(3);
        using HttpResponseMessage resposta = await agenda.GravarAsync($"sessoes/{sessao}/alteracoes",
            new { inicio, termino = inicio.AddHours(1), local = "Sala de teste" }, "\"1\"");
        await ConferirCodigoAsync(resposta, "inicio");
    }

    [Fact]
    public async Task Incluir_BancaSemPessoas_RecusaSemCampo()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarVaziaAsync();
        DesignacaoNaBanca designacao = await DesignarAteAsync(agenda, AgendaPelaRotaDeTeste.Inicio.AddDays(1));
        Guid sessao = await EsvaziarSessaoAsync(agenda);
        designacao.Revogar(designacao.Pessoa, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await agenda.Cenario.Contexto.SaveChangesAsync();
        object pedido = new { participantes = new[] { new { convocacaoId = (await agenda.NovaConvocacaoAsync()).Id } } };
        SessaoAgendada gravada = await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking().SingleAsync(item => item.Id == sessao);
        using HttpResponseMessage resposta = await agenda.GravarAsync($"sessoes/{sessao}/participantes", pedido, gravada.ETag);
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo.GetRawText());
        corpo.GetProperty("code").GetString().Should().Be(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario);
    }

    private static async Task<Guid> EsvaziarSessaoAsync(AgendaPelaRotaDeTeste agenda)
    {
        Guid convocacao = (await agenda.NovaConvocacaoAsync()).Id;
        Guid sessao = await agenda.AgendarAsync(convocacao);
        Guid participacao = await agenda.Cenario.Contexto.ParticipantesDaSessao.AsNoTracking()
            .Where(item => item.SessaoId == sessao).Select(item => item.Id).SingleAsync();
        DateTimeOffset inicio = AgendaPelaRotaDeTeste.Inicio.AddHours(2);
        using HttpResponseMessage resposta = await agenda.GravarAsync(AgendaPelaRotaDeTeste.Sessoes, new
        {
            chamadaId = agenda.ChamadaId,
            inicio,
            termino = inicio.AddHours(1),
            local = "Sala de teste",
            participantes = new[] { new { convocacaoId = convocacao, participacaoAnteriorId = participacao } },
        });
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return sessao;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Agendar_BancaCadastrada_ConfereComposicao(bool completa)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarVaziaAsync();
        Guid id = await ApoioDoCadastroDasBancas.CadastrarAoLadoAsync(agenda.Cenario.Contexto, agenda.Banca.BancaId);
        VinculosDaBanca banca = VinculosDaBanca.From(agenda.Banca.FaseId, id, agenda.Banca.EtapaId).Value!;
        if (completa) await AgendaDasBancasNoBancoDeTeste.CompletarBancaAsync(agenda.Cenario, banca);
        Guid pessoa = (await AgendaDasBancasNoBancoDeTeste.EncaminharNaChamadaAsync(agenda.Cenario, id, agenda.ChamadaId)).Id;
        using HttpResponseMessage resposta = await agenda.GravarAsync(AgendaPelaRotaDeTeste.Sessoes, agenda.PedidoDeSessao(pessoa), em: banca);
        if (completa) resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        else await ConferirCodigoAsync(resposta, "inicio");
    }

    private async Task<AgendaPelaRotaDeTeste> CriarVaziaAsync()
    {
        AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture, bancaVazia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        return agenda;
    }

    private static async Task<DesignacaoNaBanca> DesignarAteAsync(AgendaPelaRotaDeTeste agenda, DateTimeOffset fim)
    {
        PessoaDaBanca pessoa = new("emissor-de-teste", "presidencia");
        await agenda.Cenario.IncluirNaPortariaAsync(pessoa, agenda.Banca.BancaId);
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(agenda.Banca.BancaId, pessoa, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Presidencia, DateTimeOffset.UtcNow.AddDays(-1), fim);
        designacao.Designar(agenda.Cenario.PortariaId, agenda.Cenario.VersaoId, pessoa, DateTimeOffset.UtcNow.AddDays(-1));
        agenda.Cenario.Contexto.Add(designacao);
        await agenda.Cenario.Contexto.SaveChangesAsync();
        return designacao;
    }

    private static async Task ConferirCodigoAsync(HttpResponseMessage resposta, string? campo)
    {
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo.GetRawText());
        JsonElement erro = corpo.GetProperty("errors").EnumerateArray().Single();
        (erro.TryGetProperty("field", out JsonElement valor) ? valor.GetString() : null).Should().Be(campo);
        erro.GetProperty("code").GetString().Should().Be(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo.GetRawText());
        JsonElement erro = corpo.GetProperty("errors").EnumerateArray().Single();
        erro.GetProperty("field").GetString().Should().Be("inicio");
        erro.GetProperty("code").GetString().Should().Be(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario);
        erro.GetProperty("message").GetString().Should().Be("Nesse horário, a banca fica incompleta: falta 1 titular e falta quem exerça a presidência. Complete a composição da banca ou escolha outro horário.");
    }
}
