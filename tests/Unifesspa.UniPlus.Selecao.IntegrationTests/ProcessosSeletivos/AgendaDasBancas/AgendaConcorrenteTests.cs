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
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.DisputaDeCadastrosDeTeste;

/// <summary>Duas pessoas mudam a agenda ao mesmo tempo: a segunda espera a primeira e decide pelo que ela gravou.</summary>
public sealed class AgendaConcorrenteTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Agendar_UnicaTitularRevogadaDuranteAEspera_RecusaSemGravar()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        Guid designacao = (await cenario.Designacoes.DesignacoesDaBancaAsync(cenario.Banca.BancaId)).Single().Id;
        ParticipantePedido pessoa = await cenario.NovaPessoaAsync();
        Result<SessaoDaBancaGravadaDto> resultado = await DisputarAsync(fixture,
            async transacao => (await ApoioDoBloqueioDaBanca.RevogarAsync(transacao, cenario.Designacoes, cenario.Vinculos, designacao, TimeProvider.System))
                .IsSuccess.Should().BeTrue(),
            transacao => new ComandosDaAgendaNaTransacao(transacao, cenario).AgendarAsync(Presencial, pessoa));
        ConferirRecusas(resultado, ("inicio", SessaoDaBancaErrorCodes.BancaIncompletaNoHorario));
        (await cenario.Contexto.SessoesDaBanca.AsNoTracking().CountAsync(s => s.BancaId == cenario.Banca.BancaId)).Should().Be(0);
    }

    [Fact]
    public async Task Agendar_PermissaoRetiradaDuranteAEspera_RecusaSemGravar()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        ParticipantePedido pessoa = await cenario.NovaPessoaAsync();
        Result<SessaoDaBancaGravadaDto> resultado = await AgendarComPermissaoRetiradaAsync(cenario, pessoa);

        ConferirRecusas(resultado, (null, AtoDaBancaErrorCodes.DesignacaoMudou));
        resultado.Errors.Single().Error.Message.Should().Be("O seu acesso a esta banca mudou antes de a operação ser registrada.");
        (await cenario.ParticipacoesAsync(pessoa)).Should().BeEmpty();
        (await cenario.Contexto.SessoesDaBanca.AsNoTracking().CountAsync(s => s.BancaId == cenario.Banca.BancaId)).Should().Be(0);
    }

    private async Task<Result<SessaoDaBancaGravadaDto>> AgendarComPermissaoRetiradaAsync(
        AgendaDasBancasNoBancoDeTeste cenario, ParticipantePedido pessoa)
    {
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await ApoioDoBloqueioDaBanca.Repositorio(retida, ApoioDoBloqueioDaBanca.EsperaMaxima)
            .TravarParaRetiradaAsync([cenario.Banca.BancaId], CancellationToken.None);
        ComandosDaAgendaNaTransacao comandos = new(espera, cenario);
        Task<Result<SessaoDaBancaGravadaDto>> pedido = comandos.AgendarAsync(Presencial, pessoa);
        await ApoioDoBloqueioDaBanca.AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto,
            pidBloqueador: ApoioDoBloqueioDaBanca.PidDoBackend(retida.Contexto));
        comandos.RetirarPermissaoDeAgendar();
        await retida.ConfirmarAsync();
        Result<SessaoDaBancaGravadaDto> resultado = await pedido.WaitAsync(ApoioDoBloqueioDaBanca.EsperaMaxima);
        await espera.ConfirmarAsync();
        return resultado;
    }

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

    [Fact(DisplayName = "Quem agenda pela unidade grava mesmo depois da revogação da designação")]
    public async Task Gravar_AgendaComDesignacaoRevogada_Grava()
    {
        await ConferirGravacaoDaUnidadeAsync(static async (cenario, comandos, _) => await comandos.AgendarAsync(Presencial, await cenario.NovaPessoaAsync()));
        await ConferirGravacaoDaUnidadeAsync(static (_, comandos, sessao) => comandos.AlterarAsync(sessao, 1, Presencial with { Local = "Sala 4" }));
        await ConferirGravacaoDaUnidadeAsync(static async (cenario, comandos, sessao) => await comandos.IncluirAsync(sessao, 1, await cenario.NovaPessoaAsync()));
    }

    private async Task ConferirRevogacaoAsync(
        Func<AgendaDasBancasNoBancoDeTeste, ComandosDaAgendaNaTransacao, Guid, Task<Result<SessaoDaBancaGravadaDto>>> gravar)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        PessoaDaBanca presidencia = new("emissor", "presidencia-da-etapa");
        DesignacaoNaBanca designacao = await DesignarPresidenciaAsync(cenario.Designacoes, cenario.Vinculos, presidencia);
        (Guid sessao, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());

        Result<SessaoDaBancaGravadaDto> gravacao = await DisputarAsync(fixture,
            async transacao => (await ApoioDoBloqueioDaBanca.RevogarAsync(transacao, cenario.Designacoes, cenario.Vinculos, designacao.Id, TimeProvider.System))
                .IsSuccess.Should().BeTrue(),
            transacao => gravar(cenario, new(transacao, cenario, presidencia), sessao));

        ConferirRecusas(gravacao, (null, AtoDaBancaErrorCodes.DesignacaoMudou));
        (await cenario.Contexto.SessoesDaBanca.AsNoTracking().Where(gravada => gravada.BancaId == cenario.Banca.BancaId)
            .Select(gravada => gravada.VersaoDaSessao).ToListAsync()).Should().Equal(1);
    }

    private async Task ConferirGravacaoDaUnidadeAsync(
        Func<AgendaDasBancasNoBancoDeTeste, ComandosDaAgendaNaTransacao, Guid, Task<Result<SessaoDaBancaGravadaDto>>> gravar)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        PessoaDaBanca presidencia = new("emissor", "presidencia-da-etapa");
        DesignacaoNaBanca designacao = await cenario.Designacoes.DesignarAsync(cenario.Vinculos, presidencia, FuncaoNaBanca.Integrante);
        (Guid sessao, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ApoioDoBloqueioDaBanca.RevogarAsync(transacao, cenario.Designacoes, cenario.Vinculos, designacao.Id, TimeProvider.System))
            .IsSuccess.Should().BeTrue();
        await transacao.ConfirmarAsync();
        await using TransacaoQueRetemBloqueios gravacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await gravar(cenario, new(gravacao, cenario, quemConsulta: presidencia), sessao)).IsSuccess.Should().BeTrue();
        await gravacao.ConfirmarAsync();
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
