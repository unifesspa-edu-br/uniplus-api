namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class AplicacaoDaCorrecaoNoEnvio(
    UniPlusDbContext contexto, IDocumentoDaInscricaoRepository documentos, IArquivosAApagarRepository arquivosAApagar,
    ICorrecaoPendenteRepository repositorio) : IAplicacaoDaCorrecaoNoEnvio
{
    public async Task AplicarAsync(Guid inscricaoId, CorrecoesDaInscricao selecionadas, IReadOnlySet<Guid> arquivosAceitos,
        ConfiguracaoAvaliavel configuracaoDaVersao, DateTimeOffset agora, CancellationToken ct)
    {
        List<ArquivoDaApresentacao> arquivos = await contexto.ArquivosDaApresentacao.ForaDeRecurso(contexto.ApresentacoesDeDocumento)
            .Where(a => a.InscricaoId == inscricaoId).ToListAsync(ct).ConfigureAwait(false);
        Guid[] ids = [.. selecionadas.Todas.Select(static c => c.Id)];
        List<ApresentacaoDaCorrecaoPendente> apresentacoes = await contexto.ApresentacoesDaCorrecaoPendente
            .Where(a => ids.Contains(a.CorrecaoPendenteId)).ToListAsync(ct).ConfigureAwait(false);
        await AplicarCorrecoesAsync(selecionadas, apresentacoes, arquivos, arquivosAceitos, configuracaoDaVersao, agora, ct).ConfigureAwait(false);
        await RegistrarSubstituicoesAsync(inscricaoId, ct).ConfigureAwait(false);
        await repositorio.GravarAsync(selecionadas, ct).ConfigureAwait(false);
    }

    // A regra vale para o envio inteiro: outro arquivo pode entrar por uma correção diferente da que retirou.
    private async Task RegistrarSubstituicoesAsync(Guid inscricaoId, CancellationToken ct)
    {
        ArquivosNoEnvio noEnvio = await ArquivosNoEnvio.LerAsync(contexto, inscricaoId, ct).ConfigureAwait(false);
        foreach (ArquivoNoEnvio item in noEnvio.Todos.Where(a => a.Arquivo.Situacao == SituacaoDoArquivoDoCandidato.Retirado && noEnvio.FoiSubstituido(a)))
            item.Arquivo.RegistrarSubstituicao();
    }

    private async Task AplicarCorrecoesAsync(CorrecoesDaInscricao selecionadas, List<ApresentacaoDaCorrecaoPendente> apresentacoes,
        List<ArquivoDaApresentacao> arquivos, IReadOnlySet<Guid> arquivosAceitos, ConfiguracaoAvaliavel configuracaoDaVersao, DateTimeOffset agora, CancellationToken ct)
    {
        foreach (CorrecaoPendente correcao in selecionadas.Todas.ToArray())
        {
            bool restamArquivos = await AplicarCorrecaoAsync(correcao, apresentacoes, arquivos, arquivosAceitos, configuracaoDaVersao, agora, ct).ConfigureAwait(false);
            if (restamArquivos) selecionadas.ConsumirNoEnvio(correcao);
            else await repositorio.RemoverAsync(correcao, ct).ConfigureAwait(false);
        }
    }

    private async Task<bool> AplicarCorrecaoAsync(CorrecaoPendente correcao,
        List<ApresentacaoDaCorrecaoPendente> apresentacoes, List<ArquivoDaApresentacao> arquivos, IReadOnlySet<Guid> arquivosAceitos,
        ConfiguracaoAvaliavel configuracaoDaVersao, DateTimeOffset agora, CancellationToken ct)
    {
        HashSet<Guid> retiradas = await RetirarAsync(correcao, arquivos, agora, ct).ConfigureAwait(false);
        foreach (ApresentacaoDaCorrecaoPendente apresentacao in apresentacoes.Where(a => a.CorrecaoPendenteId == correcao.Id))
            await IntegrarAsync(correcao, apresentacao, arquivos, arquivosAceitos, configuracaoDaVersao, ct).ConfigureAwait(false);
        RemoverApresentacoesVazias(arquivos, retiradas);
        contexto.ChangeTracker.DetectChanges();
        return arquivos.Any(a => a.ApresentacaoDaCorrecaoPendenteId != null && apresentacoes.Any(p => p.CorrecaoPendenteId == correcao.Id && p.Id == a.ApresentacaoDaCorrecaoPendenteId));
    }

    private void RemoverApresentacoesVazias(List<ArquivoDaApresentacao> arquivos, HashSet<Guid> retiradas)
    {
        foreach (EntityEntry<ApresentacaoDeDocumento> entrada in contexto.ChangeTracker.Entries<ApresentacaoDeDocumento>()
            .Where(e => e.State == EntityState.Unchanged && retiradas.Contains(e.Entity.Id)
                && !arquivos.Any(a => a.ApresentacaoId == e.Entity.Id && contexto.Entry(a).State != EntityState.Deleted)))
        {
            contexto.ApresentacoesDeDocumento.Remove(entrada.Entity);
        }
    }

    private async Task<HashSet<Guid>> RetirarAsync(CorrecaoPendente correcao, List<ArquivoDaApresentacao> arquivos, DateTimeOffset agora, CancellationToken ct)
    {
        HashSet<Guid> retiradas = [];
        foreach (ArquivoDaApresentacao arquivo in arquivos.Where(a => correcao.ArquivosRetirados.Contains(a.Id) && a.ApresentacaoId != null))
        {
            ApresentacaoDeDocumento? apresentacao = await documentos.ObterApresentacaoAsync(arquivo.ApresentacaoId!.Value, ct).ConfigureAwait(false);
            if (apresentacao is null || contexto.Entry(apresentacao).State == EntityState.Deleted) continue;
            retiradas.Add(apresentacao.Id);
            if (arquivo.JaFoiApresentado) arquivo.Retirar(apresentacao);
            else
            {
                await AgendaDeLimpezaDoArquivoDoCandidato.AgendarAsync(arquivosAApagar, arquivo, agora, ct).ConfigureAwait(false);
                contexto.ArquivosDaApresentacao.Remove(arquivo);
            }
        }
        return retiradas;
    }

    private async Task IntegrarAsync(CorrecaoPendente correcao, ApresentacaoDaCorrecaoPendente origem,
        List<ArquivoDaApresentacao> arquivos, IReadOnlySet<Guid> arquivosAceitos, ConfiguracaoAvaliavel configuracaoDaVersao, CancellationToken ct)
    {
        List<ArquivoDaApresentacao> verificados = [.. arquivos.Where(a => a.ApresentacaoDaCorrecaoPendenteId == origem.Id
            && a.ApresentacaoId is null && a.Situacao == SituacaoDoArquivoDoCandidato.Verificado && arquivosAceitos.Contains(a.Id))];
        ExigenciaDaInscricao.Localizada? exigencia = ExigenciaDaInscricao.Localizar(configuracaoDaVersao.RegrasDeComprovacao, origem.ExigenciaId);
        if (verificados.Count == 0 || exigencia is null) return;
        ApresentacaoDeDocumento apresentacao = await ObterOuCriarAsync(correcao, origem, exigencia, ct).ConfigureAwait(false);
        foreach (ArquivoDaApresentacao arquivo in verificados) arquivo.IntegrarAApresentacao(apresentacao);
    }

    private async Task<ApresentacaoDeDocumento> ObterOuCriarAsync(CorrecaoPendente correcao, ApresentacaoDaCorrecaoPendente origem,
        ExigenciaDaInscricao.Localizada exigencia, CancellationToken ct)
    {
        ApresentacaoDeDocumento? existente = await documentos.ObterApresentacaoVigenteAsync(correcao.InscricaoId,
            origem.ExigenciaId, exigencia.GrupoRepetido, origem.MembroId, ct).ConfigureAwait(false);
        if (existente is not null && contexto.Entry(existente).State != EntityState.Deleted) return existente;
        ApresentacaoDeDocumento nova = ApresentacaoDeDocumento.Criar(correcao.InscricaoId, correcao.PreenchimentoId,
            exigencia.Exigencia, exigencia.GrupoRepetido, origem.MembroId).Value ?? throw new InvalidOperationException("A apresentação da correção é inválida.");
        await documentos.AdicionarApresentacaoAsync(nova, ct).ConfigureAwait(false);
        return nova;
    }
}
