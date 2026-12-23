namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class VinculoDosDocumentosNoEnvio(
    UniPlusDbContext contexto, IAplicacaoDaCorrecaoNoEnvio aplicacao,
    IDocumentoDaInscricaoRepository documentos, ICorrecaoPendenteRepository correcoes) : IVinculoDosDocumentosNoEnvio
{
    public async Task VincularAsync(DocumentosDoEnvio envio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envio);
        List<ApresentacaoDeDocumento> vigentes = await VigentesAsync(envio, cancellationToken).ConfigureAwait(false);
        List<ArquivoDaApresentacao> arquivos = await ArquivosAsync(envio.Enviado.InscricaoId, cancellationToken).ConfigureAwait(false);
        // O que passa a este envio se decide antes de aplicar a correção, que muda os arquivos de lugar.
        IReadOnlySet<Guid> passam = DocumentosNoEnvioDaConvocacao.QuePassamAoEnvio(vigentes, envio.PreenchimentoId,
            await JaEnviadosEmOutrasAsync(envio, cancellationToken).ConfigureAwait(false),
            await AlteradosAsync(envio, vigentes, arquivos, cancellationToken).ConfigureAwait(false));

        await TratarOsArquivosAsync(envio, vigentes, arquivos, cancellationToken).ConfigureAwait(false);
        foreach (ApresentacaoDeDocumento documento in NaoRemovidos(vigentes).Where(d => passam.Contains(d.Id)))
        {
            documento.PassarAoPreenchimento(envio.PreenchimentoId);
        }
    }

    private async Task TratarOsArquivosAsync(DocumentosDoEnvio envio, List<ApresentacaoDeDocumento> vigentes,
        List<ArquivoDaApresentacao> arquivos, CancellationToken cancellationToken)
    {
        if (!envio.Correcoes.RecebeCorrecao(envio.Enviado.FormularioCodigo))
        {
            await GuardarParaOEnvioSeguinteAsync(envio, vigentes, arquivos, cancellationToken).ConfigureAwait(false);
        }
        else if (envio.Correcoes.Todas.Count > 0)
        {
            await aplicacao.AplicarAsync(envio.Enviado.InscricaoId, envio.Correcoes, envio.ArquivosAceitos, envio.Configuracao,
                envio.Enviado.EnviadoEm!.Value, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task GuardarParaOEnvioSeguinteAsync(DocumentosDoEnvio envio, List<ApresentacaoDeDocumento> vigentes,
        List<ArquivoDaApresentacao> arquivos, CancellationToken cancellationToken)
    {
        IReadOnlyList<ArquivoDaApresentacao> aguardam = DocumentosNoEnvioDaConvocacao.QueFicamParaOEnvioSeguinte(vigentes, arquivos);
        if (aguardam.Count == 0) return;
        CorrecoesDaInscricao novas = CorrecoesDoEnviado(envio);
        CorrecaoPendente correcao = novas.DoFormulario(envio.Enviado.FormularioCodigo, envio.Enviado.Conteudo);
        ILookup<Guid?, ArquivoDaApresentacao> porDocumento = aguardam.ToLookup(static a => a.ApresentacaoId);
        ApresentacaoDeDocumento[] afetados = [.. vigentes.Where(d => porDocumento.Contains(d.Id))];
        foreach (ApresentacaoDeDocumento documento in afetados)
        {
            await PassarACorrecaoAsync(correcao, documento, porDocumento[documento.Id], cancellationToken).ConfigureAwait(false);
        }

        RemoverOsSemArquivo(afetados, arquivos);
        await correcoes.GravarAsync(novas, cancellationToken).ConfigureAwait(false);
    }

    // O formulário acabou de ser enviado: já recebe correção, e ainda não há nenhuma guardada dele.
    private static CorrecoesDaInscricao CorrecoesDoEnviado(DocumentosDoEnvio envio) => new(envio.Enviado.InscricaoId,
        new Dictionary<string, Guid>(StringComparer.Ordinal) { [envio.Enviado.FormularioCodigo] = envio.PreenchimentoId }, []);

    private async Task PassarACorrecaoAsync(CorrecaoPendente correcao, ApresentacaoDeDocumento documento,
        IEnumerable<ArquivoDaApresentacao> arquivos, CancellationToken cancellationToken)
    {
        ApresentacaoDaCorrecaoPendente emCorrecao = ApresentacaoDaCorrecaoPendente.CriarDoDocumento(correcao.Id, documento);
        await documentos.AdicionarDocumentoDaCorrecaoAsync(emCorrecao, cancellationToken).ConfigureAwait(false);
        foreach (ArquivoDaApresentacao arquivo in arquivos)
        {
            arquivo.PassarACorrecao(emCorrecao);
        }
    }

    // Detectar as mudanças antes de remover evita que a remoção do documento leve junto o arquivo que acabou de sair dele.
    private void RemoverOsSemArquivo(ApresentacaoDeDocumento[] afetados, List<ArquivoDaApresentacao> arquivos)
    {
        contexto.ChangeTracker.DetectChanges();
        contexto.ApresentacoesDeDocumento.RemoveRange(afetados.Where(d => !arquivos.Exists(a => a.ApresentacaoId == d.Id)));
    }

    private async Task<List<ApresentacaoDeDocumento>> VigentesAsync(DocumentosDoEnvio envio, CancellationToken cancellationToken)
    {
        Guid inscricaoId = envio.Enviado.InscricaoId;
        string formulario = envio.Enviado.FormularioCodigo;
        IQueryable<Guid> doFormulario = contexto.PreenchimentosDoFormulario
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId != null && p.FormularioCodigo == formulario).Select(static p => p.Id);
        List<ApresentacaoDeDocumento> lidos = await contexto.ApresentacoesDeDocumento
            .Where(d => d.InscricaoId == inscricaoId && d.RecursoId == null && doFormulario.Contains(d.PreenchimentoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. NaoRemovidos(lidos)];
    }

    private async Task<List<ArquivoDaApresentacao>> ArquivosAsync(Guid inscricaoId, CancellationToken cancellationToken) =>
        [.. NaoRemovidos(await contexto.ArquivosDaApresentacao.Where(a => a.InscricaoId == inscricaoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false))];

    private async Task<IReadOnlySet<Guid>> JaEnviadosEmOutrasAsync(DocumentosDoEnvio envio, CancellationToken cancellationToken) =>
        await contexto.PreenchimentosDoFormulario
            .Where(p => p.InscricaoId == envio.Enviado.InscricaoId && p.FormularioCodigo == envio.Enviado.FormularioCodigo
                && p.ConvocacaoId != null && p.Id != envio.PreenchimentoId && p.Situacao == SituacaoDoPreenchimento.Enviado)
            .Select(static p => p.Id).ToHashSetAsync(cancellationToken).ConfigureAwait(false);

    private async Task<IReadOnlySet<Guid>> AlteradosAsync(DocumentosDoEnvio envio, List<ApresentacaoDeDocumento> vigentes,
        List<ArquivoDaApresentacao> arquivos, CancellationToken cancellationToken) =>
        DocumentosNoEnvioDaConvocacao.AlteradosPelaCorrecao(vigentes, arquivos, envio.Correcoes,
            await documentos.ListarDocumentosPorCorrecoesAsync(envio.Correcoes, cancellationToken).ConfigureAwait(false), envio.ArquivosAceitos);

    // A pessoa retirada do grupo neste envio já teve os documentos dela marcados para remoção.
    private IEnumerable<T> NaoRemovidos<T>(IEnumerable<T> lidos) where T : class =>
        lidos.Where(l => contexto.Entry(l).State != EntityState.Deleted);
}
