namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>A conclusão do reexame dos documentos reenviados num recurso.</summary>
/// <param name="Itens">A decisão sobre cada documento pendente, na forma dos itens do parecer.</param>
public sealed record ConcluirReexameDoRecursoRequest(IReadOnlyList<DecisaoDoDocumentoRequest?>? Itens)
{
    internal IReadOnlyList<DecisaoInformada> ParaDecisoes() =>
        [.. (Itens ?? []).Select(static item => RegistrarParecerDaBancaRequest.Decisao(item))];

    // A decisão é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(ConcluirReexameDoRecursoRequest);
}
