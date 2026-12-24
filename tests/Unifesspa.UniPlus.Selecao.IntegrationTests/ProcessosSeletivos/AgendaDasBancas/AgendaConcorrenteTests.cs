namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.DisputaDeCadastrosDeTeste;

/// <summary>Duas pessoas mudam a agenda ao mesmo tempo: a segunda espera a primeira e decide pelo que ela gravou.</summary>
public sealed class AgendaConcorrenteTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Agendar_AMesmaPessoaAoMesmoTempo_SoAPrimeiraSessaoVale()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        ParticipantePedido pessoa = await cenario.NovaPessoaAsync();

        Result<SessaoDaBancaGravadaDto> segunda = await DisputarEntreComandosAsync(cenario,
            comandos => comandos.AgendarAsync(Presencial, pessoa), comandos => comandos.AgendarAsync(Presencial, pessoa));

        ConferirRecusas(segunda, ("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou));
        (await cenario.ParticipacoesAsync(pessoa)).Should().ContainSingle();
    }

    [Fact]
    public async Task Alterar_AMesmaSessaoAoMesmoTempo_RecusaASegundaPelaVersao()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessaoId, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());

        Result<SessaoDaBancaGravadaDto> segunda = await DisputarEntreComandosAsync(cenario,
            comandos => comandos.AlterarAsync(sessaoId, 1, Presencial with { Local = "Sala 4" }),
            comandos => comandos.AlterarAsync(sessaoId, 1, Presencial with { Local = "Sala 5" }));

        ConferirRecusas(segunda, (null, SessaoDaBancaErrorCodes.PrecondicaoFalhou));
        (await cenario.SessaoAsync(sessaoId)).Local.Should().Be("Sala 4");
    }

    [Fact(DisplayName = "Levar alguém embora muda a versão da sessão de origem para quem a estava alterando")]
    public async Task Alterar_SessaoDeOndeAlguemEstaSaindo_RecusaPelaVersao()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid origem, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync(), await cenario.NovaPessoaAsync());

        Result<SessaoDaBancaGravadaDto> alteracao = await DisputarEntreComandosAsync(cenario,
            comandos => comandos.AgendarAsync(Presencial, pessoas[0]), comandos => comandos.AlterarAsync(origem, 1, Presencial with { Local = "Sala 4" }));

        ConferirRecusas(alteracao, (null, SessaoDaBancaErrorCodes.PrecondicaoFalhou));
    }

    [Fact(DisplayName = "Duas pessoas trocadas entre as mesmas sessões, em sentidos opostos, não fazem um pedido esperar pelo outro sem fim")]
    public async Task Incluir_TrocaEmSentidosOpostos_ConcluiAPrimeiraERecusaASegunda()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessaoA, ParticipantePedido[] deA) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        (Guid sessaoB, ParticipantePedido[] deB) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());

        Result<SessaoDaBancaGravadaDto> segunda = await DisputarEntreComandosAsync(cenario,
            comandos => comandos.IncluirAsync(sessaoB, 1, deA[0]), comandos => comandos.IncluirAsync(sessaoA, 1, deB[0]));

        ConferirRecusas(segunda, (null, SessaoDaBancaErrorCodes.PrecondicaoFalhou));
        (await cenario.LerAsync(deA[0], deB[0])).Select(lida => lida.ParticipacaoVigente!.Sessao.Id).Should().Equal(sessaoB, sessaoB);
    }

    [Fact(DisplayName = "A designação de quem conduz, revogada enquanto o pedido espera, recusa as três gravações sem gravar nada")]
    public async Task Gravar_DesignacaoRevogadaDuranteAEspera_Recusa()
    {
        await ConferirRevogacaoAsync(static async (cenario, comandos, _) => await comandos.AgendarAsync(Presencial, await cenario.NovaPessoaAsync()));
        await ConferirRevogacaoAsync(static (_, comandos, sessao) => comandos.AlterarAsync(sessao, 1, Presencial with { Local = "Sala 4" }));
        await ConferirRevogacaoAsync(static async (cenario, comandos, sessao) => await comandos.IncluirAsync(sessao, 1, await cenario.NovaPessoaAsync()));
    }

    [Fact(DisplayName = "Quem agenda pela unidade e lê a banca pela designação não grava se ela é revogada enquanto o pedido espera")]
    public async Task Gravar_AgendaComDesignacaoRevogadaDuranteAEspera_Recusa()
    {
        await ConferirRevogacaoAsync(static async (cenario, comandos, _) => await comandos.AgendarAsync(Presencial, await cenario.NovaPessoaAsync()),
            agendaPelaUnidade: true);
        await ConferirRevogacaoAsync(static (_, comandos, sessao) => comandos.AlterarAsync(sessao, 1, Presencial with { Local = "Sala 4" }),
            agendaPelaUnidade: true);
        await ConferirRevogacaoAsync(static async (cenario, comandos, sessao) => await comandos.IncluirAsync(sessao, 1, await cenario.NovaPessoaAsync()),
            agendaPelaUnidade: true);
    }

    private async Task ConferirRevogacaoAsync(
        Func<AgendaDasBancasNoBancoDeTeste, ComandosDaAgendaNaTransacao, Guid, Task<Result<SessaoDaBancaGravadaDto>>> gravar,
        bool agendaPelaUnidade = false)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        PessoaDaBanca presidencia = new("emissor", "presidencia-da-etapa");
        DesignacaoNaBanca designacao = await cenario.Designacoes.DesignarAsync(cenario.Vinculos, presidencia, FuncaoNaBanca.Presidencia);
        (Guid sessao, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());

        Result<SessaoDaBancaGravadaDto> gravacao = await DisputarAsync(fixture,
            async transacao => (await ApoioDoBloqueioDaBanca.RevogarAsync(transacao, cenario.Designacoes, cenario.Vinculos, designacao.Id, TimeProvider.System))
                .IsSuccess.Should().BeTrue(),
            transacao => gravar(cenario, agendaPelaUnidade
                ? new(transacao, cenario, quemConsulta: presidencia) : new(transacao, cenario, presidencia), sessao));

        ConferirRecusas(gravacao, (null, AtoDaBancaErrorCodes.DesignacaoMudou));
        (await cenario.Contexto.SessoesDaBanca.AsNoTracking().Where(gravada => gravada.BancaId == cenario.Banca.BancaId)
            .Select(gravada => gravada.VersaoDaSessao).ToListAsync()).Should().Equal(1);
    }

    private Task<Result<SessaoDaBancaGravadaDto>> DisputarEntreComandosAsync(AgendaDasBancasNoBancoDeTeste cenario,
        Func<ComandosDaAgendaNaTransacao, Task<Result<SessaoDaBancaGravadaDto>>> primeira,
        Func<ComandosDaAgendaNaTransacao, Task<Result<SessaoDaBancaGravadaDto>>> segunda) =>
        DisputarAsync(fixture,
            async transacao => (await primeira(new(transacao, cenario))).IsSuccess.Should().BeTrue(),
            transacao => segunda(new(transacao, cenario)));

    private static void ConferirRecusas(Result<SessaoDaBancaGravadaDto> resultado, params (string? Campo, string Codigo)[] recusas) =>
        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(recusas);
}
