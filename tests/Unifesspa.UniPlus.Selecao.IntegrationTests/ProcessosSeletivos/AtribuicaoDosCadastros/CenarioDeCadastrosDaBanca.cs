namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Chamada = Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada;

/// <summary>O processo publicado com uma banca de etapa que recebe cadastros, com o limite e a forma de atribuição que o teste declara.</summary>
internal sealed class CenarioDeCadastrosDaBanca(
    CenarioDeDesignacaoParaAutorizacao designacoes, VinculosDaBanca banca, Guid? primeiraDaAnalise = null) : IAsyncDisposable
{
    private const int DiasDeVigencia = 3650;
    private static int _chamadas;

    internal CenarioDeDesignacaoParaAutorizacao Designacoes => designacoes;
    internal Guid ProcessoId => designacoes.ProcessoId;
    internal VinculosDaBanca Banca => banca;

    /// <summary>A banca do edital que identifica a análise; é outra quando os cadastros estão na banca que a unidade cadastrou.</summary>
    internal Guid PrimeiraDaAnalise => primeiraDaAnalise ?? banca.BancaId;

    internal static async Task<CenarioDeCadastrosDaBanca> CriarAsync(
        Func<UniPlusDbContext> criarContexto, int? limite = null, string? forma = "ESCOLHA_DO_AVALIADOR", bool comPreAnalise = false)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = await PublicarAsync(criarContexto, limite, forma, comPreAnalise);
        return new(designacoes, await designacoes.BancaDaEtapaAsync());
    }

    /// <summary>O mesmo processo com a banca da etapa decidindo por votação, em que ninguém assume cadastro.</summary>
    internal static async Task<CenarioDeCadastrosDaBanca> CriarComVotacaoAsync(
        Func<UniPlusDbContext> criarContexto, RegraDeDeliberacao? regra = null)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            criarContexto, DiasDeVigencia, regraDaVotacao: regra ?? BancasDeTeste.Regra());
        return new(designacoes, await designacoes.BancaDaEtapaAsync());
    }

    /// <summary>O mesmo processo, com os cadastros numa banca que a unidade cadastra ao lado desta e que decide pelas mesmas regras.</summary>
    internal async Task<CenarioDeCadastrosDaBanca> NaBancaCadastradaAsync()
    {
        Guid cadastrada = await ApoioDoCadastroDasBancas.CadastrarAoLadoAsync(designacoes.Contexto, banca.BancaId);
        return new(designacoes, VinculosDaBanca.From(banca.FaseId, cadastrada, banca.EtapaId).Value!, banca.BancaId);
    }

    /// <summary>O mesmo processo com as duas bancas, em que os cadastros do teste são os da banca de pré-análise.</summary>
    internal static async Task<CenarioDeCadastrosDaBanca> CriarNaPreAnaliseAsync(Func<UniPlusDbContext> criarContexto)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = await PublicarAsync(criarContexto, limite: null, "ESCOLHA_DO_AVALIADOR", comPreAnalise: true);
        return new(designacoes, await designacoes.BancaDaEtapaAsync(TipoDeBanca.PreAnaliseDocumental));
    }

    /// <summary>Os cadastros da banca de pré-análise de um processo que outro apoio já publicou.</summary>
    internal static async Task<CenarioDeCadastrosDaBanca> NaPreAnaliseDoPublicadoAsync(UniPlusDbContext contexto, Guid processoId)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes =
            await CenarioDeDesignacaoParaAutorizacao.SobrePublicadoAsync(contexto, processoId, DiasDeVigencia);
        return new(designacoes, await designacoes.BancaDaEtapaAsync(TipoDeBanca.PreAnaliseDocumental));
    }

    private static Task<CenarioDeDesignacaoParaAutorizacao> PublicarAsync(
        Func<UniPlusDbContext> criarContexto, int? limite, string? forma, bool comPreAnalise) =>
        CenarioDeDesignacaoParaAutorizacao.CriarAsync(criarContexto, DiasDeVigencia,
            declararNaBancaDaEtapa: banca => banca.DeclararDistribuicaoDosCadastros(limite, forma, "Entrevista").IsSuccess.Should().BeTrue(),
            declararNoProcesso: comPreAnalise ? PreAnaliseDeTeste.Declarar : null);

    internal Task<DesignacaoNaBanca> DesignarAsync(PessoaDaBanca pessoa, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante,
        TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular) =>
        designacoes.DesignarAsync(banca, pessoa, funcao, titularidade);

    /// <summary>Encaminha à banca a convocação de uma nova inscrição e devolve o cadastro, ainda sem avaliador.</summary>
    /// <param name="fimDoEnvio">O fim do período de envio da chamada; sem informar, ele já terminou.</param>
    internal async Task<Guid> NovoCadastroAsync(DateTimeOffset? fimDoEnvio = null) =>
        (await EncaminhamentosDeTeste.GravarUmAsync(designacoes, banca.BancaId, await NovaChamadaAsync(fimDoEnvio))).Id;

    // A leitura do período de envio busca a chamada no Ingresso.
    private async Task<Guid> NovaChamadaAsync(DateTimeOffset? fimDoEnvio = null)
    {
        Chamada chamada = ComEnvioAte(fimDoEnvio ?? ProcessoComHabilitacaoDeTeste.FimDoEnvio);
        designacoes.Contexto.Add(chamada);
        await designacoes.Contexto.SaveChangesAsync();
        return chamada.Id;
    }

    private Chamada ComEnvioAte(DateTimeOffset fim) => Chamada.Criar(ProcessoId, ChaveLocal.Criar("fase").Value!, designacoes.VersaoId,
        Interlocked.Increment(ref _chamadas), ProcessoComHabilitacaoDeTeste.InicioDoEnvio, fim, ProcessoComHabilitacaoDeTeste.InicioDoEnvio.AddDays(-1)).Value!;

    /// <summary>Encaminha a mesma convocação à banca da etapa e à de pré-análise e devolve o cadastro de cada uma.</summary>
    internal async Task<(Guid DaAnalise, Guid DaPreAnalise)> NovaConvocacaoNasDuasBancasAsync()
    {
        VinculosDaBanca preAnalise = await designacoes.BancaDaEtapaAsync(TipoDeBanca.PreAnaliseDocumental);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(designacoes);
        await EncaminhamentosDeTeste.IncluirDaChamadaAsync(
            designacoes, designacoes.VersaoId, await NovaChamadaAsync(), convocacao, banca.BancaId, preAnalise.BancaId);
        await designacoes.Contexto.SaveChangesAsync();
        Dictionary<Guid, Guid> porBanca = await (
            from avaliacao in designacoes.Contexto.AvaliacoesDaConvocacao
            join encaminhamento in designacoes.Contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
            where encaminhamento.ConvocacaoId == convocacao.Id
            select new { encaminhamento.BancaId, avaliacao.Id }).ToDictionaryAsync(par => par.BancaId, par => par.Id);
        return (porBanca[banca.BancaId], porBanca[preAnalise.BancaId]);
    }

    /// <summary>Encaminha a outra banca a convocação de um cadastro que já existe e devolve o cadastro dela nessa banca.</summary>
    internal async Task<Guid> EncaminharTambemAsync(Guid cadastro, Guid bancaId)
    {
        Guid encaminhamento = (await CadastroAsync(cadastro)).EncaminhamentoId;
        EncaminhamentoDaConvocacao atual = await designacoes.Contexto.EncaminhamentosDaConvocacao.AsNoTracking()
            .SingleAsync(registro => registro.Id == encaminhamento);
        await EncaminhamentosDeTeste.IncluirDaChamadaAsync(
            designacoes, designacoes.VersaoId, atual.ChamadaId, new(atual.ConvocacaoId, atual.InscricaoId, "AC"), bancaId);
        await designacoes.Contexto.SaveChangesAsync();
        Guid novo = designacoes.Contexto.EncaminhamentosDaConvocacao.Local
            .Single(registro => registro.ConvocacaoId == atual.ConvocacaoId && registro.BancaId == bancaId).Id;
        return designacoes.Contexto.AvaliacoesDaConvocacao.Local.Single(avaliacao => avaliacao.EncaminhamentoId == novo).Id;
    }

    /// <summary>Um cadastro que já está com a pessoa designada.</summary>
    internal async Task<Guid> NovoCadastroComAsync(DesignacaoNaBanca designacao, DateTimeOffset? fimDoEnvio = null)
    {
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(
            designacoes, banca.BancaId, await NovaChamadaAsync(fimDoEnvio));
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
        (Guid chamada, ConvocacaoDaChamada convocacao) = await ConvocarNoIngressoAsync();
        AvaliacaoDaConvocacao avaliacao = await EncaminharConvocadoAsync(chamada, convocacao);
        if (com is not null) designacoes.Contexto.Add(avaliacao.Assumir(com, DateTimeOffset.UtcNow).Value!);
        await designacoes.Contexto.SaveChangesAsync();
        return avaliacao.Id;
    }

    private async Task<(Guid Chamada, ConvocacaoDaChamada Convocacao)> ConvocarNoIngressoAsync()
    {
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(designacoes);
        Guid oferta = await designacoes.Contexto.Set<ConfiguracaoDistribuicaoVagas>().AsNoTracking()
            .Where(distribuicao => distribuicao.ProcessoSeletivoId == ProcessoId).Select(distribuicao => distribuicao.OfertaCursoOrigemId)
            .SingleAsync();
        Chamada chamada = ComEnvioAte(ProcessoComHabilitacaoDeTeste.FimDoEnvio);
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(designacoes.Contexto, chamada,
            () => ProcessoComHabilitacaoDeTeste.Grupo(oferta, "AC"), [convocacao.InscricaoId]);
        return (chamada.Id, convocacao with { Id = convocacoes[0] });
    }

    private async Task<AvaliacaoDaConvocacao> EncaminharConvocadoAsync(Guid chamada, ConvocacaoDaChamada convocacao)
    {
        AvaliacaoDaConvocacao avaliacao = EncaminhamentosDeTeste.Incluir(
            designacoes, convocacao, banca.BancaId, primeiraDaAnalise, chamadaId: chamada);
        await designacoes.Contexto.SaveChangesAsync();
        return avaliacao;
    }

    internal Task<List<AtribuicaoDaAvaliacao>> AtribuicoesAsync(params Guid[] cadastros) =>
        designacoes.Contexto.AtribuicoesDaAvaliacao.AsNoTracking().Where(atribuicao => cadastros.Contains(atribuicao.AvaliacaoId)).ToListAsync();

    internal Task<AvaliacaoDaConvocacao> CadastroAsync(Guid cadastro) =>
        designacoes.Contexto.AvaliacoesDaConvocacao.AsNoTracking().SingleAsync(avaliacao => avaliacao.Id == cadastro);

    public ValueTask DisposeAsync() => designacoes.DisposeAsync();
}
