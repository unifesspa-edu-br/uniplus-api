namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Como cada anexo do resultado é citado e intitulado. Mudar um texto exige aumentar <see cref="VersaoDoModeloDoDocumento"/>.</summary>
public static class TextosDosAnexosDoResultado
{
    public const string Classificacao = "Anexo I";
    public const string ListaDeEspera = "Anexo II";
    public const string TituloDaClassificacao = $"{Classificacao} – Classificação";
    public const string TituloDaListaDeEspera = $"{ListaDeEspera} – Lista de espera";
}
