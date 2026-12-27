namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal sealed class DocumentosDoRecursoRepository(UniPlusDbContext context) : IDocumentosDoRecurso
{
    public Task<PreenchimentoDoRecurso?> ObterPreenchimentoAsync(Guid inscricaoId, Guid prazoDeRecursoId, CancellationToken cancellationToken = default) =>
        context.PreenchimentosDoFormulario.AsNoTracking()
            .Where(preenchimento => preenchimento.InscricaoId == inscricaoId
                && preenchimento.PrazoDeRecursoId == prazoDeRecursoId && preenchimento.RecursoId != null)
            .Select(static preenchimento => new PreenchimentoDoRecurso(preenchimento.Id, preenchimento.InscricaoId, preenchimento.RecursoId!.Value))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<PreenchimentoDoRecurso> CriarPreenchimentoAsync(NovoPreenchimentoDoRecurso novo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(novo);
        PreenchimentoDoFormularioRecord preenchimento = Novo(novo);
        await context.PreenchimentosDoFormulario.AddAsync(preenchimento, cancellationToken).ConfigureAwait(false);
        return new(preenchimento.Id, novo.InscricaoId, novo.RecursoId);
    }

    public async Task<ArquivosDoRecurso> ListarArquivosAsync(PreenchimentoDoRecurso preenchimento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preenchimento);
        List<ApresentacaoDeDocumento> documentos = await context.ApresentacoesDeDocumento
            .Where(documento => documento.InscricaoId == preenchimento.InscricaoId && documento.RecursoId == preenchimento.RecursoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        Guid[] ids = [.. documentos.Select(static documento => documento.Id)];
        List<ArquivoDaApresentacao> arquivos = await context.ArquivosDaApresentacao
            .Where(arquivo => arquivo.InscricaoId == preenchimento.InscricaoId
                && (arquivo.RecursoId == preenchimento.RecursoId || (arquivo.ApresentacaoId != null && ids.Contains(arquivo.ApresentacaoId.Value))))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return new(documentos, arquivos);
    }

    // O documento apaga em cascata os arquivos dele: o que acabou de ser retirado precisa ser visto sem documento antes da remoção.
    public void RemoverDocumentoSemArquivo(ApresentacaoDeDocumento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        context.ChangeTracker.DetectChanges();
        context.ApresentacoesDeDocumento.Remove(documento);
    }

    public async Task<IReadOnlySet<(string GrupoCodigo, string MembroId)>> ListarPessoasAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default)
    {
        var pessoas = await context.OcorrenciasDeGrupoDaInscricao.AsNoTracking()
            .Where(pessoa => pessoa.InscricaoId == inscricaoId)
            .Select(static pessoa => new { pessoa.GrupoCodigo, pessoa.MembroId })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return pessoas.Select(static pessoa => (pessoa.GrupoCodigo, pessoa.MembroId)).ToHashSet();
    }

    private static PreenchimentoDoFormularioRecord Novo(NovoPreenchimentoDoRecurso novo) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = novo.InscricaoId,
        RecursoId = novo.RecursoId,
        PrazoDeRecursoId = novo.Prazo.Id,
        FormularioCodigo = novo.FormularioCodigo,
        FaseChave = novo.FaseChave,
        VersaoConfiguracaoId = novo.Prazo.VersaoConfiguracaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = novo.Instante,
        UpdatedAt = novo.Instante,
    };
}
