namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ManifestacoesDeInteresse;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>Um processo publicado, com prazos de manifestação e confirmações gravados pelo contexto real.</summary>
internal sealed class CenarioDaManifestacaoDeInteresse : IAsyncDisposable
{
    internal const string Conta = "conta-ficticia";
    internal static readonly DateTimeOffset Inicio = new(2027, 1, 29, 15, 0, 0, TimeSpan.Zero);
    internal static readonly DateTimeOffset Fim = new(2027, 2, 13, 2, 59, 0, TimeSpan.Zero);

    private readonly CenarioDeDesignacaoParaAutorizacao _publicado;

    private CenarioDaManifestacaoDeInteresse(CenarioDeDesignacaoParaAutorizacao publicado) => _publicado = publicado;

    internal UniPlusDbContext Contexto => _publicado.Contexto;

    internal Guid ProcessoId => _publicado.ProcessoId;

    internal static async Task<CenarioDaManifestacaoDeInteresse> CriarAsync(ProcessoSeletivoDbFixture fixture) =>
        new(await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture));

    internal static NumeroDaChamada Chamada(int numero) => NumeroDaChamada.Criar(numero).Value!;

    internal async Task<PrazoDaManifestacaoDeInteresse> DefinirPrazoAsync(int chamada)
    {
        PrazoDaManifestacaoConferido conferido = new(Chamada(chamada), PeriodoDaManifestacao.Criar(Inicio, Fim).Value!);
        PrazoDaManifestacaoDeInteresse prazo = PrazoDaManifestacaoDeInteresse.Definir(
            ProcessoId, _publicado.VersaoId, ChaveLocal.Criar("fase_habilitacao").Value!, conferido, Conta, Inicio.AddDays(-1));
        await GravarAsync(prazo);
        return prazo;
    }

    internal async Task<PrazoDaManifestacaoDeInteresse> AdiarAsync(PrazoDaManifestacaoDeInteresse prazo, int dias)
    {
        PrazoDaManifestacaoDeInteresse novo = prazo.Alterar(PeriodoDaManifestacao.Criar(Inicio, Fim.AddDays(dias)).Value!, Conta, Inicio)!;
        await GravarAsync(novo);
        return novo;
    }

    internal async Task<ManifestacaoDeInteresseRecebida> ConfirmarAsync(PrazoDaManifestacaoDeInteresse prazo)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(ProcessoId, Inicio.AddDays(-30));
        ManifestacaoDeInteresseRecebida confirmacao = ManifestacaoDeInteresseRecebida.Registrar(prazo, inscricao.Id, Conta, Inicio);
        await GravarAsync(inscricao, confirmacao);
        return confirmacao;
    }

    /// <summary>A inscrição que já confirmou em uma chamada confirma também na do prazo.</summary>
    internal async Task<ManifestacaoDeInteresseRecebida> ConfirmarDeNovoAsync(PrazoDaManifestacaoDeInteresse prazo, Guid inscricaoId)
    {
        ManifestacaoDeInteresseRecebida confirmacao = ManifestacaoDeInteresseRecebida.Registrar(prazo, inscricaoId, Conta, Inicio);
        await GravarAsync(confirmacao);
        return confirmacao;
    }

    internal async Task CancelarInscricaoAsync(Guid inscricaoId) =>
        await Contexto.Inscricoes.Where(i => i.Id == inscricaoId).ExecuteUpdateAsync(mudanca => mudanca
            .SetProperty(i => i.Situacao, SituacaoInscricao.Cancelada)
            .SetProperty(i => i.CanceladaEm, Inicio)
            .SetProperty(i => i.CanceladaPor, Conta));

    public ValueTask DisposeAsync() => _publicado.DisposeAsync();

    private async Task GravarAsync(params object[] registros)
    {
        Contexto.AddRange(registros);
        await Contexto.SaveChangesAsync();
        Contexto.ChangeTracker.Clear();
    }
}
