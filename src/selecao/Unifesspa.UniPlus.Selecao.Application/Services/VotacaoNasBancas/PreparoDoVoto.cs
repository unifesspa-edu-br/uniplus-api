namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>O voto conferido e cifrado, com o que se leu do cadastro.</summary>
/// <param name="Documentos">O que a pessoa leu do cadastro.</param>
/// <param name="Recusas">As recusas do conteúdo do voto.</param>
/// <param name="Voto">O voto cifrado; nulo quando o conteúdo tem recusa.</param>
internal sealed record VotoLido(DocumentosDaVotacao Documentos, IReadOnlyList<FieldError> Recusas, VotoPreparado? Voto)
{
    public override string ToString() => nameof(VotoLido);
}

/// <summary>
/// Confere o conteúdo do voto contra o que se leu do cadastro e o cifra antes dos bloqueios, porque a cifra depende de outro
/// serviço. A recusa do conteúdo só é respondida junto das recusas pela situação.
/// </summary>
public sealed class PreparoDoVoto(ICifradorDoParecer cifrador)
{
    internal async Task<VotoLido> PrepararAsync(
        VotoDoPedido pedido, DocumentosDaVotacao documentos, CancellationToken cancellationToken)
    {
        VotoInformado informado = new(
            pedido.Sentido, pedido.Observacao, pedido.Marcacoes, documentos.Comprovantes, documentos.EscolhaDaListaId);
        IReadOnlyList<string> chaves = documentos.Conteudo.ChavesDeConferencia();
        IReadOnlyList<FieldError> recusas = informado.Recusas(chaves);
        VotoPreparado? preparado = recusas.Count == 0
            ? await cifrador.CifrarAsync(informado.EmClaro(chaves), cancellationToken).ConfigureAwait(false)
            : null;
        return new(documentos, recusas, preparado);
    }
}
