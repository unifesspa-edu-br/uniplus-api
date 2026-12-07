namespace Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;

using Wolverine.Attributes;

/// <summary>Remove as chaves definitivas dos documentos removidos.</summary>
[MessageIdentity("Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos.RemoverArquivosDoRascunhoExcluido")]
public sealed record RemoverArquivosDosDocumentosRemovidos(IReadOnlyList<string> Chaves)
{
    /// <summary>Quanto a mensagem espera depois da exclusão antes de ser entregue.</summary>
    public static TimeSpan Atraso { get; } = TimeSpan.FromDays(3);
}
