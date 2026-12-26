namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

/// <summary>Uma das gravações acrescentadas ao PDF gerado, com a forma já conferida.</summary>
/// <param name="Objetos">Os objetos gravados nela, na ordem do arquivo.</param>
/// <param name="Tabelas">A tabela de referências, ou as duas: primeiro a clássica, depois a de stream.</param>
/// <param name="Startxref">A posição da tabela que o fim da revisão aponta.</param>
/// <param name="Inicio">A posição do primeiro byte dela.</param>
/// <param name="DepoisDoEof">A posição logo depois de <c>%%EOF</c>, sem contar a quebra de linha.</param>
/// <param name="Fim">A posição seguinte ao último byte dela, já contada a quebra de linha depois de <c>%%EOF</c>.</param>
public sealed record RevisaoDoPdf(
    IReadOnlyList<ObjetoDoPdf> Objetos,
    IReadOnlyList<TabelaDeReferencias> Tabelas,
    int Startxref,
    int Inicio,
    int DepoisDoEof,
    int Fim)
{
    /// <summary>De onde a revisão seguinte precisa partir.</summary>
    public EstadoDePartida EstadoFinal => new(Startxref, Tabelas[0].Trailer);

    /// <summary>
    /// Diz se as tabelas correspondem aos objetos gravados, se partem do fim da revisão anterior e, quando são duas, se
    /// declaram o mesmo.
    /// </summary>
    public bool CorrespondeAsTabelas(EstadoDePartida anterior) =>
        Tabelas[0].CorrespondeA(Objetos, anterior) && Tabelas.Skip(1).All(Tabelas[0].DeclaraOMesmoQue);
}
