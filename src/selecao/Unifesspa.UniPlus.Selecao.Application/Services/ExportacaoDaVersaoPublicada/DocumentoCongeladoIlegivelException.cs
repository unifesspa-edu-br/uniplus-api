namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

internal sealed class DocumentoCongeladoIlegivelException(string referencia, string caminho)
    : InvalidOperationException($"Referência {referencia} ilegível em {caminho}.")
{
    public string Referencia { get; } = referencia;
    public string Caminho { get; } = caminho;
}
