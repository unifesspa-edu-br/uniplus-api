namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>O resultado de um parecer e a decisão sobre cada documento dele, na ordem em que os documentos foram gravados.</summary>
public sealed record DecisoesDoParecer(ConteudoDoParecer Conteudo, IReadOnlyList<ConteudoDoItemDoParecer> Documentos)
{
    public override string ToString() => nameof(DecisoesDoParecer);
}
