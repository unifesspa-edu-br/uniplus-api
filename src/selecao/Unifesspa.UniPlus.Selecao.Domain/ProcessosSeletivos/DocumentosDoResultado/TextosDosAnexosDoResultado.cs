namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Como cada anexo do resultado é citado e intitulado. Mudar um texto exige aumentar <see cref="VersaoDoModeloDoDocumento"/>.</summary>
public static class TextosDosAnexosDoResultado
{
    public const string Classificacao = "Anexo I";
    public const string ListaDeEspera = "Anexo II";
    public const string TituloDaClassificacao = $"{Classificacao} – Classificação";
    public const string TituloDaListaDeEspera = $"{ListaDeEspera} – Lista de espera";
    public const string TituloDaHabilitacao = "Resultado da habilitação";

    public static string DoPapel(PapelDaPublicacaoPrevista papel) => papel switch
    {
        PapelDaPublicacaoPrevista.Preliminar => "preliminar",
        PapelDaPublicacaoPrevista.Definitivo => "definitivo",
        _ => throw new ArgumentOutOfRangeException(nameof(papel), papel, "Papel da publicação sem texto."),
    };
}
