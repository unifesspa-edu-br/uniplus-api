namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

/// <summary>
/// O processo publicado em que a banca da etapa declara a forma da sessão, e uma chamada cujas convocações foram encaminhadas a ela. As
/// sessões são gravadas pelos comandos, em transação própria já confirmada.
/// </summary>
internal sealed class AgendaDasBancasNoBancoDeTeste(ProcessoSeletivoDbFixture fixture, CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca vinculos)
    : IAsyncDisposable
{
    private const int DiasDeVigencia = 3650;
    private const string EmissorDeTeste = "emissor-de-teste";
    private const string PrefixoDaPresidencia = "presidencia-";
    internal static readonly DateTimeOffset Inicio = DateTimeOffset.UtcNow.AddDays(10);
    private readonly Guid _chamadaId = Guid.CreateVersion7();

    internal static DadosDaSessaoNoPedido Presencial { get; } = new(Inicio, Inicio.AddHours(1), "Sala 3 do prédio de teste");
    internal static DadosDaSessaoNoPedido Videoconferencia { get; } = new(Inicio, Inicio.AddHours(1), null);

    internal CenarioDeDesignacaoParaAutorizacao Designacoes => cenario;
    internal UniPlusDbContext Contexto => cenario.Contexto;
    internal VinculosDaBanca Vinculos => vinculos;
    internal BancaNaChamada Banca => new(cenario.ProcessoId, vinculos.BancaId, _chamadaId);

    internal static async Task<AgendaDasBancasNoBancoDeTeste> CriarAsync(ProcessoSeletivoDbFixture fixture, bool porVideoconferencia = false)
    {
        CenarioDeDesignacaoParaAutorizacao cenario = await PublicarAsync(fixture.CreateDbContext, porVideoconferencia);
        VinculosDaBanca banca = await cenario.BancaDaEtapaAsync();
        await CompletarBancaAsync(cenario, banca);
        return new(fixture, cenario, banca);
    }

    internal static async Task CompletarBancaAsync(CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca banca)
    {
        await cenario.DesignarAsync(banca, new PessoaDaBanca(EmissorDeTeste, $"{PrefixoDaPresidencia}{Guid.NewGuid():N}"), FuncaoNaBanca.Presidencia);
    }

    internal static async Task<DesignacaoNaBanca> DesignarPresidenciaAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca banca, PessoaDaBanca pessoa)
    {
        List<DesignacaoNaBanca> anteriores = await cenario.Contexto.Set<DesignacaoNaBanca>()
            .Where(item => item.BancaId == banca.BancaId && item.FuncaoNaBanca == FuncaoNaBanca.Presidencia
                && item.RevogadaEm == null && item.Pessoa.Emissor == EmissorDeTeste && item.Pessoa.ContaId.StartsWith(PrefixoDaPresidencia)).ToListAsync();
        anteriores.ForEach(static item => item.Revogar(item.Pessoa, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue());
        await cenario.Contexto.SaveChangesAsync();
        return await cenario.DesignarAsync(banca, pessoa, FuncaoNaBanca.Presidencia);
    }

    internal static BancaNoHorario BancaCompletaParaConferencia(Guid bancaId, DateTimeOffset agora)
    {
        PessoaDaBanca pessoa = new("emissor-de-teste", "presidencia");
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(bancaId, pessoa, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Presidencia, agora.AddDays(-1), null);
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), pessoa, agora.AddDays(-1));
        return new(new(bancaId, [designacao], []), new(1, 1, 0, true, false));
    }

    /// <summary>Publica o processo em que a banca da etapa declara a forma da sessão e, se pedido, há outra banca na mesma etapa.</summary>
    internal static Task<CenarioDeDesignacaoParaAutorizacao> PublicarAsync(
        Func<UniPlusDbContext> criarContexto, bool porVideoconferencia, bool comSegundaBanca = false)
    {
        SessaoDaBanca sessao = (porVideoconferencia
            ? SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://salas.example.org/banca", "banca")
            : SessaoDaBanca.Criar("PRESENCIAL", "Sala 3 do prédio de teste", null, "banca")).Value!;
        return CenarioDeDesignacaoParaAutorizacao.CriarAsync(criarContexto, DiasDeVigencia, comSegundaBanca,
            declararNaBancaDaEtapa: banca => banca.DeclararSessaoELiberacao(sessao, null));
    }

    /// <summary>Põe na sessão, direto no banco, os links já cifrados que o teste informa.</summary>
    /// <remarks>As salas ficam com o link informado, como no comando: por criar, o trabalho em segundo plano apagaria os links.</remarks>
    internal static Task<int> GravarLinksAsync(UniPlusDbContext contexto, Guid sessaoId, byte[] daEntrevista, byte[] daDiscussao) =>
        contexto.Database.ExecuteSqlAsync($"""
            UPDATE selecao.sessoes_da_banca
            SET link_da_entrevista_cifrado = {daEntrevista}, link_da_discussao_cifrado = {daDiscussao},
                entrevista_situacao = CASE WHEN entrevista_situacao IS NULL THEN NULL ELSE 'LINK_INFORMADO' END,
                discussao_situacao = CASE WHEN discussao_situacao IS NULL THEN NULL ELSE 'LINK_INFORMADO' END,
                salas_revisao = salas_revisao + 1
            WHERE id = {sessaoId}
            """);

    /// <summary>Move para agora o período da sessão já marcada, que o comando não aceita no passado: em andamento ou, se pedido, já terminada.</summary>
    internal static async Task ComecarAsync(UniPlusDbContext contexto, Guid sessaoId, bool terminada = false)
    {
        DateTimeOffset termino = DateTimeOffset.UtcNow.AddMinutes(terminada ? -5 : 50);
        await contexto.Database.ExecuteSqlAsync(
            $"UPDATE selecao.sessoes_da_banca SET inicia_em = {termino.AddHours(-1)}, termina_em = {termino} WHERE id = {sessaoId}");
    }

    /// <summary>Move a sessão já marcada para antes do primeiro dia permitido, como ela fica quando o envio é prorrogado.</summary>
    internal static Task<int> MoverParaAntesDoDiaPermitidoAsync(UniPlusDbContext contexto, Guid sessaoId)
    {
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(-5);
        return contexto.Database.ExecuteSqlAsync(
            $"UPDATE selecao.sessoes_da_banca SET inicia_em = {inicio}, termina_em = {inicio.AddHours(1)} WHERE id = {sessaoId}");
    }

    /// <summary>Encaminha à banca a convocação de uma nova inscrição na chamada do cenário, ou em outra, e devolve o pedido de quem não tem sessão.</summary>
    internal async Task<ParticipantePedido> NovaPessoaAsync(Guid? chamadaId = null)
    {
        ConvocacaoDaChamada convocacao = await EncaminharNaChamadaAsync(cenario, vinculos.BancaId, chamadaId ?? Banca.ChamadaId);
        return new(convocacao.Id, null);
    }

    /// <summary>Convoca uma nova inscrição na chamada informada e a encaminha à banca.</summary>
    internal static async Task<ConvocacaoDaChamada> EncaminharNaChamadaAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid bancaId, Guid chamadaId)
    {
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(chamadaId, EncaminhamentosDeTeste.NumeroDaChamadaDeTeste, cenario.ProcessoId, cenario.VersaoId), convocacao, bancaId, bancaId, DateTimeOffset.UtcNow);
        cenario.Contexto.AddRange(encaminhamento, AvaliacaoDaConvocacao.Do(encaminhamento));
        await cenario.Contexto.SaveChangesAsync();
        return convocacao;
    }

    /// <summary>Marca a sessão e devolve o pedido que leva cada pessoa dela a outra, na ordem recebida.</summary>
    internal async Task<(Guid SessaoId, ParticipantePedido[] Pessoas)> AgendarAsync(DadosDaSessaoNoPedido dados, params ParticipantePedido[] pessoas)
    {
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Guid sessaoId = (await new ComandosDaAgendaNaTransacao(transacao, this).AgendarAsync(dados, pessoas)).Value!.Id;
        await transacao.ConfirmarAsync();
        return (sessaoId, await ComAParticipacaoVigenteAsync(pessoas));
    }

    internal async Task<ParticipantePedido[]> ComAParticipacaoVigenteAsync(params ParticipantePedido[] pessoas)
    {
        IReadOnlyList<AvaliacaoNaAgenda> lidas = await LerAsync(pessoas);
        return [.. pessoas.Select(pessoa => pessoa with
        {
            ParticipacaoAnteriorId = lidas.Single(lida => lida.ConvocacaoId == pessoa.ConvocacaoId).ParticipacaoVigente?.ParticipacaoId,
        })];
    }

    internal async Task<IReadOnlyList<AvaliacaoNaAgenda>> LerAsync(params ParticipantePedido[] pessoas)
    {
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        return await ComandosDaAgendaNaTransacao.Repositorio(leitura)
            .ListarAvaliacoesNaAgendaAsync(Banca, [.. pessoas.Select(pessoa => pessoa.ConvocacaoId)], CancellationToken.None);
    }

    internal Task<SessaoAgendada> SessaoAsync(Guid id) => Contexto.SessoesDaBanca.AsNoTracking().SingleAsync(sessao => sessao.Id == id);

    internal async Task<IReadOnlyList<ParticipanteDaSessao>> ParticipacoesAsync(ParticipantePedido pessoa)
    {
        Guid avaliacaoId = (await LerAsync(pessoa)).Should().ContainSingle().Which.AvaliacaoId;
        return await Contexto.ParticipantesDaSessao.AsNoTracking().Where(participante => participante.AvaliacaoId == avaliacaoId).ToListAsync();
    }

    public ValueTask DisposeAsync() => cenario.DisposeAsync();
}
