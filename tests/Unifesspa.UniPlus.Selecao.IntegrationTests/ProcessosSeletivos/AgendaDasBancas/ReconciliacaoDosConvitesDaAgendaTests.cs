namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;

public sealed class ReconciliacaoDosConvitesDaAgendaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const FinalidadeDosConvitesDaSessao Entrevista = FinalidadeDosConvitesDaSessao.Entrevista;
    private const FinalidadeDosConvitesDaSessao Discussao = FinalidadeDosConvitesDaSessao.Discussao;

    [Fact]
    public async Task Listar_Remarcacao_ConservaIdentidadeERecusaVersaoAnterior()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture, porVideoconferencia: true);
        (Guid id, _) = await cenario.AgendarAsync(Videoconferencia, await cenario.NovaPessoaAsync());
        SessaoParaReconciliarConvites antes = (await ListarAsync(cenario.Banca)).Should().ContainSingle().Which;
        (await RevisarAsync(cenario.Banca, new(antes, Entrevista, 0, 3))).Should().Be(1);

        await RemarcarAsync(cenario, id);
        SessaoParaReconciliarConvites depois = (await ListarAsync(cenario.Banca)).Should().ContainSingle().Which;
        (depois.SessaoId, depois.VersaoDaSessao, depois.NumeroDaRemarcacao, depois.ParticipacaoVigenteId)
            .Should().Be((id, 2, 1, antes.ParticipacaoVigenteId));
        depois.TerminaEm.Should().BeAfter(antes.TerminaEm);
        (await RevisarAsync(cenario.Banca, new(antes, Entrevista, 1, 3))).Should().BeNull();
        (await RevisarAsync(cenario.Banca, new(depois, Entrevista, 1, 3))).Should().Be(2);
    }

    [Fact]
    public async Task Listar_TransferenciaDaUltimaPessoa_MantemOrigemParaCancelarConvites()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture, porVideoconferencia: true);
        (Guid origem, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Videoconferencia, await cenario.NovaPessoaAsync());
        SessaoParaReconciliarConvites marcada = (await ListarAsync(cenario.Banca)).Should().ContainSingle().Which;
        (await RevisarAsync(cenario.Banca, new(marcada, Discussao, 0, 1))).Should().Be(1);
        (Guid destino, _) = await cenario.AgendarAsync(Videoconferencia with { Inicio = Inicio.AddHours(2), Termino = Inicio.AddHours(3) }, pessoas);

        IReadOnlyList<SessaoParaReconciliarConvites> lidas = await ListarAsync(cenario.Banca);
        SessaoParaReconciliarConvites vazia = lidas.Should().ContainSingle(sessao => sessao.SessaoId == origem).Which;
        vazia.Situacao.Should().Be(SituacaoDaSessaoParaConvites.SemParticipantes);
        vazia.ParticipacaoVigenteId.Should().BeNull();
        lidas.Should().Contain(sessao => sessao.SessaoId == destino && sessao.Situacao == SituacaoDaSessaoParaConvites.Agendada);
        (await RevisarAsync(cenario.Banca, new(vazia, Discussao, 1, 1))).Should().Be(2);
    }

    [Fact]
    public async Task Atualizar_MudancaDosConvidadosEReentrega_AvancaApenasAFinalidadeAtualizada()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture, porVideoconferencia: true);
        await cenario.AgendarAsync(Videoconferencia, await cenario.NovaPessoaAsync());
        SessaoParaReconciliarConvites sessao = (await ListarAsync(cenario.Banca)).Should().ContainSingle().Which;
        (await RevisarAsync(cenario.Banca, new(sessao, Entrevista, 0, 1))).Should().Be(1);
        (await RevisarAsync(cenario.Banca, new(sessao, Discussao, 0, 1))).Should().Be(1);

        RevisaoDeConvitesPedida pedido = new(sessao, Entrevista, 1, 2);
        (await RevisarAsync(cenario.Banca, pedido)).Should().Be(2);
        (await RevisarAsync(cenario.Banca, pedido)).Should().BeNull();
        (await RevisarAsync(cenario.Banca, pedido with { RevisaoEsperada = 2 })).Should().Be(2);
        (await RevisarAsync(cenario.Banca, pedido with { RevisaoEsperada = 2, RevisaoDosConvidados = 1 })).Should().BeNull();
        (await ObterRevisaoAsync(cenario.Banca, sessao.SessaoId, Discussao)).Should().Be(1);
    }

    [Fact]
    public async Task Listar_IdExplicitoDeOutraBancaOuProcesso_RespeitaOEscopo()
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = await PublicarAsync(fixture.CreateDbContext, porVideoconferencia: true, comSegundaBanca: true);
        VinculosDaBanca banca = await designacoes.BancaDaEtapaAsync();
        await CompletarBancaAsync(designacoes, banca);
        await using AgendaDasBancasNoBancoDeTeste cenario = new(fixture, designacoes, banca);
        (Guid id, _) = await cenario.AgendarAsync(Videoconferencia, await cenario.NovaPessoaAsync());
        SessaoParaReconciliarConvites sessao = (await ListarAsync(cenario.Banca)).Should().ContainSingle().Which;
        (await RevisarAsync(cenario.Banca, new(sessao, Entrevista, 0, 1))).Should().Be(1);

        BancaNaChamada outra = cenario.Banca with { BancaId = (await designacoes.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao)).BancaId };
        BancaNaChamada outroProcesso = cenario.Banca with { ProcessoSeletivoId = Guid.CreateVersion7() };
        await ConferirOutroEscopoAsync(outra, id, sessao);
        await ConferirOutroEscopoAsync(outroProcesso, id, sessao);
        (await ObterRevisaoAsync(outra, id, Entrevista)).Should().Be(0);
        (await ObterRevisaoAsync(cenario.Banca, id, Entrevista)).Should().Be(1);
    }

    private async Task ConferirOutroEscopoAsync(BancaNaChamada banca, Guid id, SessaoParaReconciliarConvites sessao)
    {
        (await ListarAsync(banca, id)).Should().BeEmpty();
        (await RevisarAsync(banca, new(sessao, Entrevista, 1, 2))).Should().BeNull();
    }

    [Fact]
    public async Task Listar_SessaoTerminada_SoRetornaQuandoAcompanhadaOuPedidaExplicitamente()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture, porVideoconferencia: true);
        (Guid id, _) = await cenario.AgendarAsync(Videoconferencia, await cenario.NovaPessoaAsync());
        await ComecarAsync(cenario.Contexto, id, terminada: true);

        (await ListarAsync(cenario.Banca)).Should().BeEmpty();
        SessaoParaReconciliarConvites terminada = (await ListarAsync(cenario.Banca, id)).Should().ContainSingle().Which;
        terminada.Situacao.Should().Be(SituacaoDaSessaoParaConvites.Encerrada);
        terminada.ParticipacaoVigenteId.Should().NotBeNull();
    }

    private async Task RemarcarAsync(AgendaDasBancasNoBancoDeTeste cenario, Guid sessaoId)
    {
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        ComandosDaAgendaNaTransacao comandos = new(transacao, cenario);
        (await comandos.AlterarAsync(sessaoId, 1, Videoconferencia with { Termino = Inicio.AddHours(2) })).IsSuccess.Should().BeTrue();
        await transacao.ConfirmarAsync();
    }

    private async Task<IReadOnlyList<SessaoParaReconciliarConvites>> ListarAsync(BancaNaChamada banca, params Guid[] conhecidas)
    {
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        return await Reconciliador(transacao.Contexto).ListarSobTravaAsync(banca.ProcessoSeletivoId, banca.BancaId, conhecidas, CancellationToken.None);
    }

    private async Task<long?> RevisarAsync(BancaNaChamada banca, RevisaoDeConvitesPedida pedido)
    {
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        long? numero = await Reconciliador(transacao.Contexto).AtualizarRevisaoAsync(banca.ProcessoSeletivoId, banca.BancaId, pedido, CancellationToken.None);
        await transacao.Contexto.SaveChangesAsync();
        await transacao.ConfirmarAsync();
        return numero;
    }

    private async Task<long> ObterRevisaoAsync(BancaNaChamada banca, Guid id, FinalidadeDosConvitesDaSessao finalidade)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await Reconciliador(contexto).ObterRevisaoAsync(banca.ProcessoSeletivoId, banca.BancaId, id, finalidade, CancellationToken.None);
    }

    private static ReconciliacaoDosConvitesDaAgenda Reconciliador(UniPlusDbContext contexto) =>
        new(contexto, new ComposicaoDaBancaRepository(contexto, Options.Create(new TravaDoProcessoOptions())),
            ComandosDaAgendaNaTransacao.Repositorio(contexto), TimeProvider.System);
}
