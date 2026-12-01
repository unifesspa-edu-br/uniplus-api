namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal sealed class RemocaoDosDocumentosDaPessoa(UniPlusDbContext contexto, IDocumentoDaInscricaoRepository repositorio)
{
    public async Task RemoverAsync(IEnumerable<OcorrenciaDeGrupoDaInscricaoRecord> pessoas, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        foreach (OcorrenciaDeGrupoDaInscricaoRecord pessoa in pessoas)
        {
            List<ApresentacaoDeDocumento> documentos = await DocumentosDaPessoa(contexto.ApresentacoesDeDocumento, pessoa)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            Guid[] ids = [.. documentos.Select(static d => d.Id)];
            List<ArquivoDaApresentacao> arquivos = await contexto.ArquivosDaApresentacao
                .Where(a => a.ApresentacaoId != null && ids.Contains(a.ApresentacaoId.Value)).ToListAsync(cancellationToken).ConfigureAwait(false);
            await RemoverAsync(documentos, arquivos, agora, cancellationToken).ConfigureAwait(false);
        }
    }

    internal static IQueryable<ApresentacaoDeDocumento> DocumentosDaPessoa(
        IQueryable<ApresentacaoDeDocumento> documentos, OcorrenciaDeGrupoDaInscricaoRecord pessoa) =>
        documentos.Where(d => d.InscricaoId == pessoa.InscricaoId
            && d.GrupoCodigo == pessoa.GrupoCodigo && d.MembroId == pessoa.MembroId);

    internal async Task RemoverAsync(
        IReadOnlyList<ApresentacaoDeDocumento> documentos, IReadOnlyList<ArquivoDaApresentacao> arquivos,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        foreach (ArquivoDaApresentacao arquivo in arquivos)
        {
            await TratarArquivoAsync(documentos, arquivo, agora, cancellationToken).ConfigureAwait(false);
        }
        contexto.ApresentacoesDeDocumento.RemoveRange(documentos);
    }

    private async Task TratarArquivoAsync(IReadOnlyList<ApresentacaoDeDocumento> documentos, ArquivoDaApresentacao arquivo,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (arquivo.ApresentadoEm is not null)
        {
            arquivo.Retirar(documentos.Single(d => d.Id == arquivo.ApresentacaoId));
            return;
        }
        await AgendaDeLimpezaDoArquivoDoCandidato.AgendarAsync(repositorio, arquivo, agora, cancellationToken).ConfigureAwait(false);
        contexto.ArquivosDaApresentacao.Remove(arquivo);
    }
}
