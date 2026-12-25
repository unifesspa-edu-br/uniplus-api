namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Lê os envios das inscrições sem trazer resposta da pessoa: do comprovante vêm a identificação, o instante, o vínculo verificado e,
/// com os documentos, a lista de documentos dele, porque o restante repete o que a pessoa respondeu.
/// </summary>
public sealed class LeitorDosEnviosDasInscricoes(UniPlusDbContext contexto) : ILeitorDosEnviosDasInscricoes
{
    public async Task<EnviosDasInscricoes> ListarAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        List<FormularioEnviado> formularios = await Enviados(contexto.PreenchimentosDoFormulario.AsNoTracking(), inscricaoIds)
            .Select(static p => new FormularioEnviado(p.Id, p.InscricaoId, p.ConvocacaoId, p.FormularioCodigo!, p.EnviadoEm!.Value))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<ComprovanteDoEnvio> comprovantes = await contexto.ComprovantesInscricao.AsNoTracking()
            .Where(c => inscricaoIds.Contains(c.InscricaoId))
            .Select(static c => new ComprovanteDoEnvio(c.Id, c.InscricaoId, c.ConvocacaoId, c.FormularioCodigo, c.Instante, c.Vinculo))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(formularios, comprovantes);
    }

    public async Task<DocumentosDosEnvios> ListarDocumentosAsync(
        IReadOnlyCollection<Guid> preenchimentoIds, IReadOnlyCollection<Guid> comprovanteIds, CancellationToken cancellationToken)
    {
        List<ApresentacaoDeDocumento> apresentacoes = await contexto.ApresentacoesDeDocumento.AsNoTracking()
            .Where(d => d.RecursoId == null && preenchimentoIds.Contains(d.PreenchimentoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        Guid[] ids = [.. apresentacoes.Select(static d => d.Id)];
        // O arquivo da correção ainda não enviada tem outra chave, a da correção, e por isso não vem.
        List<ArquivoDaApresentacao> arquivos = await contexto.ArquivosDaApresentacao.AsNoTracking()
            .Where(a => a.ApresentacaoId != null && ids.Contains(a.ApresentacaoId.Value))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<DocumentosComprovados> comprovados = await contexto.ComprovantesInscricao.AsNoTracking()
            .Where(c => comprovanteIds.Contains(c.Id))
            .Select(static c => new DocumentosComprovados(c.InscricaoId, c.Documentos))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(apresentacoes, arquivos, comprovados);
    }

    /// <summary>Os formulários enviados na inscrição e nas convocações dela; nem rascunho, nem formulário de recurso.</summary>
    internal static IQueryable<PreenchimentoDoFormularioRecord> Enviados(
        IQueryable<PreenchimentoDoFormularioRecord> preenchimentos, IReadOnlyCollection<Guid> inscricaoIds) =>
        preenchimentos.Where(p => inscricaoIds.Contains(p.InscricaoId) && p.Motivo == MotivoDoPreenchimento.Formulario
            && p.RecursoId == null && p.Situacao == SituacaoDoPreenchimento.Enviado);
}
