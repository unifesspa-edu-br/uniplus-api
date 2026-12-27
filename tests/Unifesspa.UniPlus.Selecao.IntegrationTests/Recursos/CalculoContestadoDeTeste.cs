namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>O motivo do parecer e as inscrições das outras pessoas que constam do cálculo publicado.</summary>
internal sealed record CalculoContestado(MotivoDeDecisao Motivo, Guid[] Outras);

/// <summary>
/// O cálculo da classificação que o ato do prazo de recurso publicou, com o parecer desfavorável dado sobre quem recorreu, que o
/// cálculo eliminou.
/// </summary>
internal static class CalculoContestadoDeTeste
{
    internal const string Justificativa = "O documento fictício não atende ao item do edital.";
    internal const string JustificativaDeOutraInscricao = "O resultado da outra inscrição tem justificativa própria.";
    internal const string ItemDescumprido = "3.8";

    /// <summary>Grava o cálculo com a ligação ao ato já gravado, e o parecer.</summary>
    internal static async Task<CalculoContestado> PublicarAsync(
        IServiceProvider servicos, CenarioDaVotacaoPelaApi cenario, JulgamentoDeRecurso julgamento)
    {
        Guid[] outras = await InscreverOutrasAsync(cenario.Processo);
        CalculoDaClassificacao calculo = await PublicarCalculoAsync(cenario.Processo, [.. outras[..^1], julgamento.InscricaoId, outras[^1]]);
        MotivoDeDecisao motivo = await EscolherMotivoAsync(cenario);
        await DarParecerAsync(servicos, cenario.Processo, calculo, (julgamento.InscricaoId, motivo.Id), Justificativa);
        await DarParecerAsync(servicos, cenario.Processo, calculo, (outras[^1], motivo.Id), JustificativaDeOutraInscricao);
        return new(motivo, outras);
    }

    private static async Task<Guid[]> InscreverOutrasAsync(CenarioDeDesignacaoParaAutorizacao processo)
    {
        InscricaoRecord[] inscricoes = [.. Enumerable.Range(0, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida)
            .Select(_ => ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(processo.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio))];
        processo.Contexto.AddRange(inscricoes.Cast<object>());
        await processo.Contexto.SaveChangesAsync();
        return [.. inscricoes.Select(static inscricao => inscricao.Id)];
    }

    private static async Task<CalculoDaClassificacao> PublicarCalculoAsync(CenarioDeDesignacaoParaAutorizacao processo, Guid[] inscricoes)
    {
        ConfiguracaoPublicada edital = await JulgamentoComRecursoNoBanco.EditalDaVersaoAsync(processo);
        string item = IdentidadeDoItemDoEdital.Dos(edital.Cronograma.CronogramaFases, edital.Avaliacao.Etapas)[
            RecursoContraAClassificacaoDoPsr.ItemDoPreliminar(edital)].Chave;
        CalculoDaClassificacao calculo = Calcular(processo, edital, item, inscricoes);
        AtoDoProcesso ato = await processo.Contexto.Set<AtoDoProcesso>()
            .SingleAsync(publicado => publicado.ProcessoSeletivoId == processo.ProcessoId && publicado.ItemDoEdital == item);
        new CalculosDaClassificacaoRepository(processo.Contexto).Adicionar(calculo);
        processo.Contexto.Add(PublicacaoDoCalculo.Registrar(ato, calculo.Id, calculo.OcorrenciaDoItem()));
        await processo.Contexto.SaveChangesAsync();
        return calculo;
    }

    private static CalculoDaClassificacao Calcular(
        CenarioDeDesignacaoParaAutorizacao processo, ConfiguracaoPublicada edital, string item, Guid[] inscricoes) =>
        CalculoDaClassificacao.Registrar(
            OcorrenciaDoItemDoEdital.Criar(processo.ProcessoId, item, PublicacaoDoItemDoEdital.PrimeiroCiclo), 1,
            new(processo.VersaoId, edital.Avaliacao.Etapas.Single().Id, new string('b', 64)),
            ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(inscricoes, soPelaRedacao: 1, edital.Vagas.DistribuicaoVagas.Single().OfertaCursoOrigemId),
            new("conta-ficticia", "Servidora de Teste", DateTimeOffset.UtcNow.AddDays(-3)));

    private static async Task<MotivoDeDecisao> EscolherMotivoAsync(CenarioDaVotacaoPelaApi cenario)
    {
        MotivoDeDecisao motivo = MotivoFicticioDeTeste.Novo(TipoMotivoDeDecisao.Classificacao, SentidoDoMotivo.Desfavoravel);
        cenario.Processo.Contexto.AddRange(motivo, MotivoFicticioDeTeste.EscolhidoPara(cenario.Julgamento, motivo));
        await cenario.Processo.Contexto.SaveChangesAsync();
        return motivo;
    }

    private static async Task DarParecerAsync(IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao processo,
        CalculoDaClassificacao calculo, (Guid InscricaoId, Guid MotivoId) dado, string justificativa)
    {
        ConteudoDoParecerDaClassificacao conteudo = new(
            dado.MotivoId, ItensDoEditalDescumpridos.Criar([ItemDescumprido], "itensDescumpridos").Value!, await CifrarAsync(servicos, justificativa));
        ParecerDaClassificacao parecer = ParecerDaClassificacao.Registrar(
            calculo, SituacaoDaPessoaNoCalculo.DasPessoas(calculo, [dado.InscricaoId]).Single(), (await processo.BancaDaEtapaAsync()).BancaId,
            conteudo, new("conta-ficticia", "Avaliadora de Teste", DateTimeOffset.UtcNow.AddDays(-3)), substituiId: null);
        new PareceresDaClassificacaoRepository(processo.Contexto).Adicionar(parecer);
        await processo.Contexto.SaveChangesAsync();
    }

    private static async Task<TextoSensivelCifrado> CifrarAsync(IServiceProvider servicos, string texto)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<ICifradorDeTextoSensivel>()
            .CifrarAsync(TextoSensivel.Criar(texto), CancellationToken.None);
    }
}
