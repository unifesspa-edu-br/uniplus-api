namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using ValueObjects;

public sealed class DocumentosDoPreenchimento(
    Guid preenchimentoId, IReadOnlyList<ApresentacaoDeDocumento> documentos,
    IReadOnlyList<ArquivoDaApresentacao> arquivos, IReadOnlyList<DocumentoDoComprovante> comprovante)
{
    public void EncerrarPrazo(DateTimeOffset fim)
    {
        ArquivosDosComprovantes enviados = new(comprovante);
        foreach (ApresentacaoDeDocumento documento in documentos.Where(d => d.PreenchimentoId == preenchimentoId))
        {
            foreach (ArquivoDaApresentacao arquivo in arquivos.Where(a => a.ApresentacaoId == documento.Id))
            {
                if (enviados.Contem(documento, arquivo))
                    arquivo.ApresentarNoFimDoPrazo(fim);
            }
        }
    }
}
