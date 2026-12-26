namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Uma coluna da planilha: o cabeçalho e a largura. O texto que não cabe na largura quebra dentro da célula.</summary>
public sealed record ColunaDaPlanilha
{
    /// <exception cref="ArgumentException">O cabeçalho está em branco, ou a largura não é positiva.</exception>
    public ColunaDaPlanilha(string cabecalho, int larguraEmMilimetros)
    {
        DocumentoComTabelas.ExigirTextoVisivel(cabecalho, nameof(cabecalho));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(larguraEmMilimetros);

        (Cabecalho, LarguraEmMilimetros) = (cabecalho, larguraEmMilimetros);
    }

    public string Cabecalho { get; }

    public int LarguraEmMilimetros { get; }
}
