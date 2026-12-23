namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>O processo publicado com uma banca de etapa que recebe cadastros, com o limite e a forma de atribuição que o teste declara.</summary>
internal sealed class CenarioDeCadastrosDaBanca(CenarioDeDesignacaoParaAutorizacao designacoes, VinculosDaBanca banca) : IAsyncDisposable
{
    private const int DiasDeVigencia = 3650;
    private static int _chamadas;

    internal CenarioDeDesignacaoParaAutorizacao Designacoes => designacoes;
    internal Guid ProcessoId => designacoes.ProcessoId;
    internal VinculosDaBanca Banca => banca;

    internal static async Task<CenarioDeCadastrosDaBanca> CriarAsync(
        Func<UniPlusDbContext> criarContexto, int? limite = null, string? forma = "ESCOLHA_DO_AVALIADOR", bool comPreAnalise = false)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(criarContexto, DiasDeVigencia,
            declararNaBancaDaEtapa: banca => banca.DeclararDistribuicaoDosCadastros(limite, forma, "Entrevista").IsSuccess.Should().BeTrue(),
            declararNoProcesso: comPreAnalise ? PreAnaliseDeTeste.Declarar : null);
        return new(designacoes, await designacoes.BancaDaEtapaAsync());
    }

    internal Task<DesignacaoNaBanca> DesignarAsync(PessoaDaBanca pessoa, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante) =>
        designacoes.DesignarAsync(banca, pessoa, funcao);

    /// <summary>Encaminha à banca a convocação de uma nova inscrição e devolve o cadastro, ainda sem avaliador.</summary>
    internal async Task<Guid> NovoCadastroAsync() => (await EncaminhamentosDeTeste.GravarUmAsync(designacoes, banca.BancaId)).Id;

    /// <summary>Encaminha a mesma convocação à banca da etapa e à de pré-análise e devolve o cadastro de cada uma.</summary>
    internal async Task<(Guid DaAnalise, Guid DaPreAnalise)> NovaConvocacaoNasDuasBancasAsync()
    {
        VinculosDaBanca preAnalise = await designacoes.BancaDaEtapaAsync(TipoDeBanca.PreAnaliseDocumental);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(designacoes);
        await EncaminhamentosDeTeste.IncluirAsync(designacoes, designacoes.VersaoId, convocacao, banca.BancaId, preAnalise.BancaId);
        await designacoes.Contexto.SaveChangesAsync();
        Dictionary<Guid, Guid> porBanca = await (
            from avaliacao in designacoes.Contexto.AvaliacoesDaConvocacao
            join encaminhamento in designacoes.Contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
            where encaminhamento.ConvocacaoId == convocacao.Id
            select new { encaminhamento.BancaId, avaliacao.Id }).ToDictionaryAsync(par => par.BancaId, par => par.Id);
        return (porBanca[banca.BancaId], porBanca[preAnalise.BancaId]);
    }

    /// <summary>Um cadastro que já está com a pessoa designada.</summary>
    internal async Task<Guid> NovoCadastroComAsync(DesignacaoNaBanca designacao)
    {
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(designacoes, banca.BancaId);
        designacoes.Contexto.Add(avaliacao.Assumir(designacao, DateTimeOffset.UtcNow).Value!);
        await designacoes.Contexto.SaveChangesAsync();
        return avaliacao.Id;
    }

    /// <summary>
    /// Um cadastro cuja convocação existe também no Ingresso, com o período de envio encerrado: a consulta do cadastro aberto lê o
    /// período lá. Está com a pessoa informada ou disponível.
    /// </summary>
    internal async Task<Guid> NovoCadastroConvocadoAsync(DesignacaoNaBanca? com = null)
    {
        AvaliacaoDaConvocacao avaliacao = await EncaminharConvocadoAsync(await ConvocarNoIngressoAsync());
        if (com is not null) designacoes.Contexto.Add(avaliacao.Assumir(com, DateTimeOffset.UtcNow).Value!);
        await designacoes.Contexto.SaveChangesAsync();
        return avaliacao.Id;
    }

    private async Task<ConvocacaoDaChamada> ConvocarNoIngressoAsync()
    {
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(designacoes);
        Guid oferta = await designacoes.Contexto.Set<ConfiguracaoDistribuicaoVagas>().AsNoTracking()
            .Where(distribuicao => distribuicao.ProcessoSeletivoId == ProcessoId).Select(distribuicao => distribuicao.OfertaCursoOrigemId)
            .SingleAsync();
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(designacoes.Contexto,
            ProcessoComHabilitacaoDeTeste.NovaChamada(ProcessoId, designacoes.VersaoId, "fase", Interlocked.Increment(ref _chamadas)),
            () => ProcessoComHabilitacaoDeTeste.Grupo(oferta, "AC"), [convocacao.InscricaoId]);
        return convocacao with { Id = convocacoes[0] };
    }

    private async Task<AvaliacaoDaConvocacao> EncaminharConvocadoAsync(ConvocacaoDaChamada convocacao)
    {
        await EncaminhamentosDeTeste.IncluirAsync(designacoes, designacoes.VersaoId, convocacao, banca.BancaId);
        await designacoes.Contexto.SaveChangesAsync();
        Guid encaminhamento = designacoes.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.ConvocacaoId == convocacao.Id).Id;
        return designacoes.Contexto.AvaliacoesDaConvocacao.Local.Single(a => a.EncaminhamentoId == encaminhamento);
    }

    internal Task<List<AtribuicaoDaAvaliacao>> AtribuicoesAsync(params Guid[] cadastros) =>
        designacoes.Contexto.AtribuicoesDaAvaliacao.AsNoTracking().Where(atribuicao => cadastros.Contains(atribuicao.AvaliacaoId)).ToListAsync();

    internal Task<AvaliacaoDaConvocacao> CadastroAsync(Guid cadastro) =>
        designacoes.Contexto.AvaliacoesDaConvocacao.AsNoTracking().SingleAsync(avaliacao => avaliacao.Id == cadastro);

    public ValueTask DisposeAsync() => designacoes.DisposeAsync();
}
