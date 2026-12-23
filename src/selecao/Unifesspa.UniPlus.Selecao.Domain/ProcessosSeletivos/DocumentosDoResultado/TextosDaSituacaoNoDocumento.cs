namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>O texto de cada situação no documento. Mudar um texto exige aumentar <see cref="VersaoDoModeloDoDocumento"/>.</summary>
public static class TextosDaSituacaoNoDocumento
{
    public static string De(SituacaoNoDocumento situacao) => situacao switch
    {
        SituacaoNoDocumento.ClassificadaEmVaga => "Classificado",
        SituacaoNoDocumento.EmListaDeEspera => $"Em lista de espera (ver {TextosDosAnexosDoResultado.ListaDeEspera})",
        SituacaoNoDocumento.ClassificadaEmOutroCurso => "Classificado em outro curso",
        SituacaoNoDocumento.NaoClassificada => "Não classificado",
        SituacaoNoDocumento.Eliminada => "Eliminado",
        _ => throw new ArgumentOutOfRangeException(nameof(situacao), situacao, "Situação desconhecida."),
    };
}
