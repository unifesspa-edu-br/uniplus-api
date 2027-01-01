namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// O julgamento do recurso que uma inscrição nova apresentou em um prazo próprio, em um processo publicado que já tem as
/// bancas. A decisão contestada é de uma fase do processo, porque as consultas da banca dizem o nome dela. Só a inscrição de
/// Fernanda Drumond informa nome social, para haver um nome a exibir e inscrições sem nome.
/// </summary>
internal static class JulgamentoComRecursoNoBanco
{
    /// <summary>Grava o recurso e o julgamento encaminhado a cada uma das bancas, na ordem dada.</summary>
    internal static async Task<JulgamentoDeRecurso> GravarAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, Cpf pessoa, DateTimeOffset fimDoPrazo, params Guid[] bancas) =>
        await GravarContraAsync(servicos, cenario, pessoa, fimDoPrazo, await DecisaoDaFaseAsync(cenario), bancas);

    /// <summary>A decisão da matéria informada na fase de recurso, tomada ou não em uma chamada.</summary>
    internal static async Task<DecisaoContestada> DecisaoDaFaseAsync(CenarioDeDesignacaoParaAutorizacao cenario,
        TipoMotivoDeDecisao materia = TipoMotivoDeDecisao.Classificacao, Guid? chamadaId = null)
    {
        List<FaseCronograma> fases = await cenario.Contexto.Set<FaseCronograma>().Include(item => item.BancasRequeridas)
            .Where(item => item.ProcessoSeletivoId == cenario.ProcessoId).ToListAsync();
        FaseCronograma fase = fases.SingleOrDefault(item => item.BancasRequeridas.Any(banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos))
            ?? fases.Single();
        return DecisaoContestada.Criar(LugarDaDecisao.DaFase(fase.TipoFaseOrigemId), materia, alvo: null, chamadaId);
    }

    /// <summary>Grava o julgamento de um recurso contra a decisão informada, que diz a matéria julgada.</summary>
    internal static async Task<JulgamentoDeRecurso> GravarContraAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, Cpf pessoa, DateTimeOffset fimDoPrazo,
        DecisaoContestada contestada, params Guid[] bancas)
    {
        // O prazo de recurso do resultado de uma chamada só existe sobre um item publicado do edital.
        IdentidadeDoItemDoEdital? item = contestada.ChamadaId is null ? null : await ItemDoPreliminarAsync(cenario);
        return await GravarSobreAsync(servicos, cenario, pessoa, fimDoPrazo, (contestada, item), bancas);
    }

    /// <summary>
    /// Grava o recurso contra o resultado publicado como o item do edital que tem recurso, e o julgamento encaminhado à banca: a
    /// consulta do que a pessoa escreveu lê o formulário desse item.
    /// </summary>
    internal static async Task<JulgamentoDeRecurso> GravarSobreOResultadoDoItemAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, Cpf pessoa, DateTimeOffset fimDoPrazo, Guid banca)
    {
        IdentidadeDoItemDoEdital item = await ItemDoPreliminarAsync(cenario);

        return await GravarSobreAsync(servicos, cenario, pessoa, fimDoPrazo, (await DecisaoDaFaseAsync(cenario), item), banca);
    }

    private static async Task<IdentidadeDoItemDoEdital> ItemDoPreliminarAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        ConfiguracaoPublicada configuracao = await EditalDaVersaoAsync(cenario);
        return IdentidadeDoItemDoEdital
            .Dos(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas)[
                RecursoContraAClassificacaoDoPsr.ItemDoPreliminar(configuracao)];
    }

    /// <summary>A configuração da versão publicada do processo, como as rotas a leem do banco.</summary>
    internal static async Task<ConfiguracaoPublicada> EditalDaVersaoAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        VersaoConfiguracao versao = await cenario.Contexto.Set<VersaoConfiguracao>().AsNoTracking()
            .SingleAsync(publicada => publicada.Id == cenario.VersaoId);
        return new EnvelopeCodec().Reidratar(versao).ValorEsperado().Configuracao;
    }

    /// <summary>
    /// Grava o recurso de uma inscrição já enviada contra o resultado publicado como o item do edital, com o prazo de recurso
    /// terminado, e o julgamento encaminhado à banca. Devolve também o ato que abriu o prazo.
    /// </summary>
    internal static async Task<(JulgamentoDeRecurso Julgamento, Guid AtoId)> GravarDaInscricaoAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, Guid inscricaoId,
        (DecisaoContestada Contestada, IdentidadeDoItemDoEdital? Item) resultado, params Guid[] bancas)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        InscricaoDoRecurso inscricao = await DaInscricaoAsync(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), inscricaoId);
        return await RecorrerAsync(
            escopo.ServiceProvider, cenario, inscricao, DateTimeOffset.UtcNow.AddHours(-1), resultado, bancas);
    }

    /// <summary>Publica o resultado da chamada como o item do edital e abre o prazo de recurso, sem recurso nenhum nele.</summary>
    internal static async Task<PrazoDeRecurso> AbrirPrazoDaChamadaAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, (IdentidadeDoItemDoEdital Item, Guid ChamadaId) resultado,
        DateTimeOffset fim)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        return await AbrirPrazoAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), cenario, fim, resultado.Item, resultado.ChamadaId);
    }

    private static async Task<JulgamentoDeRecurso> GravarSobreAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, Cpf pessoa, DateTimeOffset fimDoPrazo,
        (DecisaoContestada Contestada, IdentidadeDoItemDoEdital? Item) resultado, params Guid[] bancas)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        InscricaoDoRecurso inscricao = await InscreverAsync(escopo.ServiceProvider, cenario.ProcessoId, pessoa);
        return (await RecorrerAsync(escopo.ServiceProvider, cenario, inscricao, fimDoPrazo, resultado, bancas)).Julgamento;
    }

    private static async Task<(JulgamentoDeRecurso Julgamento, Guid AtoId)> RecorrerAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, InscricaoDoRecurso inscricao, DateTimeOffset fimDoPrazo,
        (DecisaoContestada Contestada, IdentidadeDoItemDoEdital? Item) resultado, params Guid[] bancas)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        PrazoDeRecurso prazo = await AbrirPrazoAsync(banco, cenario, fimDoPrazo, resultado.Item, resultado.Contestada.ChamadaId);
        RecursoApresentado recurso = await ApresentarAsync(servicos, prazo, inscricao, resultado.Contestada);
        JulgamentoDeRecurso julgamento = Encaminhado(recurso, cenario.VersaoId, bancas);
        await servicos.GetRequiredService<IJulgamentosDeRecurso>().AdicionarAsync(julgamento);
        await banco.SaveChangesAsync();
        return (julgamento, prazo.AtoId);
    }

    // O comprovante da inscrição, e não o de um envio da convocação.
    private static Task<InscricaoDoRecurso> DaInscricaoAsync(UniPlusDbContext banco, Guid inscricaoId) => banco.ComprovantesInscricao
        .AsNoTracking().Where(emitido => emitido.InscricaoId == inscricaoId && emitido.ConvocacaoId == null)
        .Select(static emitido => new InscricaoDoRecurso(emitido.InscricaoId, emitido.NumeroInscricao, emitido.Id)).SingleAsync();

    /// <summary>
    /// Grava outro recurso da mesma pessoa contra a mesma decisão, em outro prazo, sem o reunir a julgamento nenhum: quem o reúne é
    /// o consumidor do recurso recebido.
    /// </summary>
    internal static async Task<RecursoApresentado> RecorrerDeNovoAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, JulgamentoDeRecurso julgamento, DateTimeOffset fimDoPrazo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoDoRecurso inscricao = await DaInscricaoAsync(banco, julgamento.InscricaoId);
        PrazoDeRecurso prazo = await AbrirPrazoAsync(banco, cenario, fimDoPrazo);
        return await ApresentarAsync(escopo.ServiceProvider, prazo, inscricao, julgamento.Contestada);
    }

    /// <summary>
    /// Grava o recurso de uma inscrição nova contra a decisão informada, sem julgamento: quem o abre é o consumidor do recurso
    /// recebido.
    /// </summary>
    internal static async Task<RecursoApresentado> GravarSemJulgamentoAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, Cpf pessoa, DateTimeOffset fimDoPrazo,
        DecisaoContestada contestada)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        InscricaoDoRecurso inscricao = await InscreverAsync(escopo.ServiceProvider, cenario.ProcessoId, pessoa);
        PrazoDeRecurso prazo = await AbrirPrazoAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), cenario, fimDoPrazo, chamadaId: contestada.ChamadaId);
        return await ApresentarAsync(escopo.ServiceProvider, prazo, inscricao, contestada);
    }

    private static async Task<InscricaoDoRecurso> InscreverAsync(IServiceProvider servicos, Guid processoId, Cpf pessoa)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(pessoa, processoId, conta: $"conta-{Guid.NewGuid():N}");
        string numero = Guid.NewGuid().ToString("N")[..12];
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, numero, Conteudo(pessoa)).ValorEsperado();
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);
        await servicos.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return new(inscricao.Id, numero, comprovante.Id);
    }

    private static ConteudoDoEnvio? Conteudo(Cpf pessoa) => pessoa == PersonasDeTeste.FernandaDrumond
        ? new()
        {
            Respostas = CenarioDaInscricaoGravada.Respostas(
                ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("DESEJA_NOME_SOCIAL", true),
                ("NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond)),
            // Os nomes da conta vêm nas respostas admitidas, e a inscrição é recusada sem eles.
            Admitidas = ListagemDasInscricoesEnviadasTests.AdmitidasComNomeCivilESocial(),
            Derivados = CenarioDaInscricaoGravada.Respostas(("FAIXA_ETARIA", 25)),
        }
        : null;

    // O ato é gravado pelo repositório, que repete o processo na publicação com chamada.
    private static async Task<PrazoDeRecurso> AbrirPrazoAsync(
        UniPlusDbContext banco, CenarioDeDesignacaoParaAutorizacao cenario, DateTimeOffset fim, IdentidadeDoItemDoEdital? item = null,
        Guid? chamadaId = null)
    {
        Guid documento = await banco.DocumentosAPublicar.Where(confirmado => confirmado.ProcessoSeletivoId == cenario.ProcessoId)
            .Select(static confirmado => confirmado.Id).FirstAsync();
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(-2);
        ContextoDaPublicacao? contexto = chamadaId is { } chamada ? new(chamada, cenario.VersaoId, null) : null;
        AtoDoProcesso ato = Resultado(cenario.ProcessoId, documento, inicio, (item, contexto));
        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(ato, cenario.VersaoId, new(inicio, inicio, fim));
        await new AtoDoProcessoRepository(banco).AdicionarAsync(ato);
        banco.Add(prazo);
        await banco.SaveChangesAsync();
        return prazo;
    }

    private static AtoDoProcesso Resultado(
        Guid processoId, Guid documentoId, DateTimeOffset publicadoEm,
        (IdentidadeDoItemDoEdital? Item, ContextoDaPublicacao? Contexto) publicado) => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(
            // O banco exige que o tipo do ato com chamada seja o do item publicado.
            Guid.CreateVersion7(), processoId, publicado.Item?.AtoCodigo ?? "RESULTADO", "Resultado", $"{Guid.NewGuid().ToString("N")[..8]}/2026",
            DateOnly.FromDateTime(publicadoEm.UtcDateTime), "Pessoa de Teste", "ceps", "processo-de-teste", documentoId, [],
            PublicacaoDoItem: publicado.Item is null
                ? null
                : PublicacaoDoItemDoEdital.Original(publicado.Item, PublicacaoDoItemDoEdital.PrimeiroCiclo, null, publicado.Contexto)),
        publicadoEm).ValorEsperado();

    private static async Task<RecursoApresentado> ApresentarAsync(
        IServiceProvider servicos, PrazoDeRecurso prazo, InscricaoDoRecurso inscricao, DecisaoContestada contestada)
    {
        RecursoApresentado recurso = RecursoApresentado.Criar(
            prazo, inscricao, CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, contestada),
            prazo.InicioDaContagem.AddMinutes(1));
        await servicos.GetRequiredService<IRecursosApresentados>().AdicionarAsync(recurso);
        await servicos.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return recurso;
    }

    private static JulgamentoDeRecurso Encaminhado(RecursoApresentado recurso, Guid versaoId, Guid[] bancas)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            recurso.ProcessoSeletivoId, recurso.InscricaoId, recurso.Decisoes[0].Decisao, agora);
        julgamento.Receber(recurso.Decisoes[0]);
        foreach (Guid banca in bancas)
        {
            julgamento.Encaminhar(banca, versaoId, agora).ValorEsperado();
        }

        return julgamento;
    }
}
