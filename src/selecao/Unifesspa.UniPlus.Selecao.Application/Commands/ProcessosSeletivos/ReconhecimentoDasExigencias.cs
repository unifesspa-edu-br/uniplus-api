namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Chaves;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

internal sealed class ReconhecimentoDasExigencias
{
    private readonly Dictionary<string, DocumentoExigido> _reconhecidas;
    private readonly ChavesEmUso _chaves = new();

    internal ReconhecimentoDasExigencias(
        IEnumerable<DocumentoExigido> existentes,
        IReadOnlyList<RegraDeComprovacao> mantidas,
        IReadOnlyList<RegraDeComprovacaoInformada> entradas)
    {
        ReservarAsChaves(mantidas.SelectMany(static regra => regra.EnumerarRegraEItens())
            .Select(static regra => regra.DocumentoExigido).OfType<DocumentoExigido>());

        HashSet<string> solicitadas = [.. entradas.Select(static regra => regra.Documento?.Chave).OfType<string>()];
        _reconhecidas = existentes.Where(documento => solicitadas.Contains(documento.Chave.Valor) && !_chaves.Contem(documento.Chave))
            .ToDictionary(static documento => documento.Chave.Valor, StringComparer.Ordinal);
        ReservarAsChaves(_reconhecidas.Values);
        ReservarAsChavesIndicadas(entradas);
    }

    private void ReservarAsChaves(IEnumerable<DocumentoExigido> documentos)
    {
        foreach (DocumentoExigido documento in documentos)
        {
            _chaves.Adicionar(documento.Chave);
        }
    }

    // A chave que o pedido indica como exigência de envio não é dada a uma exigência nova, que ficaria ligada sem ter sido escolhida.
    private void ReservarAsChavesIndicadas(IReadOnlyList<RegraDeComprovacaoInformada> entradas)
    {
        foreach (RegraDeComprovacaoInformada regra in entradas)
        {
            if (regra.Documento?.ExigenciaDeEnvioChave is { } indicada && ChaveLocal.Criar(indicada) is { IsSuccess: true } chave)
            {
                _chaves.Adicionar(chave.Value);
            }

            ReservarAsChavesIndicadas(regra.Itens ?? []);
        }
    }

    internal Result<DocumentoExigido> Criar(string? chaveInformada, string codigo, DocumentoExigidoDeclarado declarado)
    {
        DocumentoExigido? existente = null;
        if (chaveInformada is not null)
        {
            _reconhecidas.Remove(chaveInformada, out existente);
        }
        ChaveLocal chave = existente?.Chave ?? FormacaoDeChaveLocal.Formar("exigencia", codigo, _chaves);
        _chaves.Adicionar(chave);
        Result<DocumentoExigido> criado = DocumentoExigido.Criar(chave, declarado);
        if (criado.IsFailure || existente is null)
        {
            return criado;
        }
        IndeferimentoDoDocumento indeferimento = declarado.Indeferimento with { ConsequenciaDoDescumprimento = criado.Value!.ConsequenciaDoDescumprimento?.Codigo() };
        return Result<DocumentoExigido>.Success(DocumentoExigido.Reidratar(chave, existente.Id, declarado with { Indeferimento = indeferimento }));
    }
}
