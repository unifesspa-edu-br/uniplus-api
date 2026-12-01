namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using ValueObjects;

public sealed class DocumentosDoPreenchimento(
    Guid preenchimentoId, IReadOnlyList<ApresentacaoDeDocumento> documentos,
    IReadOnlyList<ArquivoDaApresentacao> arquivos, IReadOnlyList<DocumentoDoComprovante> comprovante)
{
    public void EncerrarPrazo(DateTimeOffset fim)
    {
        foreach (ApresentacaoDeDocumento documento in documentos.Where(d => d.PreenchimentoId == preenchimentoId))
        {
            foreach (ArquivoDaApresentacao arquivo in arquivos.Where(a => a.ApresentacaoId == documento.Id))
            {
                bool consta = arquivo.HashSha256 is not null && comprovante.Any(c => c.ExigenciaId == documento.ExigenciaId
                    && string.Equals(c.OcorrenciaId, documento.MembroId, StringComparison.Ordinal)
                    && c.Arquivos.Any(a => string.Equals(a.HashSha256, arquivo.HashSha256, StringComparison.Ordinal)));
                if (consta)
                    arquivo.ApresentarNoFimDoPrazo(fim);
            }
        }
    }
}
