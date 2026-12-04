namespace Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Syntax;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

public sealed class ConferenciaDoTextoFormatado : IConferenciaDoTextoFormatado
{
    private const string MensagemDeProfundidadeDoMarkdig = "Markdown elements in the input are too deeply nested - depth limit exceeded. Input is most likely not sensible or is a very large table.";
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables().UseAlertBlocks().UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UsePreciseSourceLocation().Build();

    public IReadOnlyList<RecusaDoTextoFormatado> Conferir(string textoNormalizado)
    {
        ArgumentNullException.ThrowIfNull(textoNormalizado);
        MarkdownDocument documento;
        try
        {
            documento = Markdown.Parse(textoNormalizado, Pipeline);
        }
        catch (ArgumentException ex) when (ex.Message == MensagemDeProfundidadeDoMarkdig)
        {
            return [new RecusaDoTextoFormatado(1, MotivoDaRecusaDoTextoFormatado.AninhamentoExcessivo)];
        }

        return ConferirDocumento(documento, textoNormalizado);
    }

    private static RecusaDoTextoFormatado[] ConferirDocumento(MarkdownDocument documento, string textoNormalizado)
    {
        var recusas = new List<RecusaDoTextoFormatado>();
        foreach (ElementoDoTexto elemento in ElementosDoTexto.Percorrer(documento))
        {
            RecusasDosBlocos.Adicionar(elemento, textoNormalizado, recusas);
            RecusasDosTrechos.Adicionar(elemento, recusas);
        }

        return recusas.OrderBy(r => r.Linha).ToArray();
    }
}
