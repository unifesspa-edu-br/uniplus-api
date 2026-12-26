namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static AgendaPelaRotaDeTeste;

/// <summary>O encerramento da banca e a agenda dela: o que impede encerrar e o que a banca encerrada já não aceita.</summary>
[Collection(CascadingCollection.Name)]
public sealed class BancaEncerradaNaAgendaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    private const string BancaEncerrada = "uniplus.selecao.cadastro_de_bancas.banca_encerrada";

    [Theory(DisplayName = "A banca com sessão marcada e pessoa sem resultado não se encerra")]
    [InlineData("indica")]
    [InlineData("designada")]
    public async Task Encerrar_ComSessaoMarcadaEPessoaSemResultado_Recusa(string situacao)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync(situacao);
        await agenda.ConcederAsync(PermissaoSelecao.BancasDesignar);
        await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);

        using HttpResponseMessage resposta = await agenda.GravarAsync("encerramento", new { });

        await ConferirRecusaAsync(resposta, "uniplus.selecao.cadastro_de_bancas.banca_com_pendencias");
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("1 pessoa sem resultado e 1").And.Contain("marcada");
    }

    [Theory(DisplayName = "A banca encerrada não marca, não altera e não recebe pessoa na sessão")]
    [InlineData("indica")]
    [InlineData("designada")]
    public async Task Gravar_BancaEncerrada_RecusaAsTres(string situacao)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync(situacao);
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);
        Guid outra = (await agenda.NovaConvocacaoAsync()).Id;
        await EncerrarNoBancoAsync(agenda);

        using HttpResponseMessage marcada = await agenda.GravarAsync(Sessoes, agenda.PedidoDeSessao(outra));
        using HttpResponseMessage alterada = await agenda.GravarAsync($"{Sessoes}/{sessao}/alteracoes", OutroTermino(), "\"1\"");
        using HttpResponseMessage incluida = await agenda.GravarAsync($"{Sessoes}/{sessao}/participantes", Participantes(outra), "\"1\"");

        foreach (HttpResponseMessage resposta in new[] { marcada, alterada, incluida })
        {
            await ConferirRecusaAsync(resposta, BancaEncerrada);
        }
    }

    [Theory(DisplayName = "A banca encerrada continua na lista de quem agenda, sem poder agendar, e as sessões não trazem ações")]
    [InlineData("indica")]
    [InlineData("designada")]
    public async Task Consultar_BancaEncerrada_SemAcoes(string situacao)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemAgendaAsync(situacao);
        await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);
        await EncerrarNoBancoAsync(agenda);

        JsonElement sessao = (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).EnumerateArray().Single();
        JsonElement banca = (await agenda.BancasComSessoesAsync()).Single();

        sessao.TryGetProperty("acoes", out _).Should().BeFalse();
        (banca.GetProperty("podeAgendar").GetBoolean(), banca.GetProperty("encerrada").GetBoolean()).Should().Be((false, true));
    }

    private async Task<AgendaPelaRotaDeTeste> CriarComQuemAgendaAsync(string situacao)
    {
        AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        if (situacao == "indica")
        {
            await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        }
        else
        {
            await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
            await agenda.HabilitarParaConsultarAsync();
        }
        return agenda;
    }

    private static object OutroTermino() => new { inicio = Inicio, termino = Inicio.AddHours(2) };

    private static object Participantes(Guid convocacaoId) => new { participantes = new[] { new { convocacaoId } } };

    // O encerramento pela API é recusado enquanto há pessoa sem resultado; o teste o grava direto, numa banca que já tem sessão marcada.
    internal static async Task EncerrarNoBancoAsync(AgendaPelaRotaDeTeste agenda)
    {
        UniPlusDbContext contexto = agenda.Cenario.Contexto;
        IdentidadeDaBanca identidade = await contexto.Set<IdentidadeDaBanca>().SingleAsync(banca => banca.Id == agenda.Banca.BancaId);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Encerrar(new PessoaDaBanca("emissor", "quem-encerrou"), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        contexto.Add(cadastro);
        await contexto.SaveChangesAsync();
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, string codigo)
    {
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo.GetRawText());
        corpo.GetProperty("code").GetString().Should().Be(codigo);
    }
}
