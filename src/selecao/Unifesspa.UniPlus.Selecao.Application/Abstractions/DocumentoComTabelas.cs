namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using System.Text;

using Unifesspa.UniPlus.Kernel.Extensions;

/// <summary>
/// Um documento feito de seções com tabelas e, no fim, de quem o assina. Leva só texto puro: a formatação e a troca dos
/// caracteres especiais são de quem gera o arquivo.
/// </summary>
/// <remarks>Os textos podem trazer nome de pessoa, por isso <see cref="ToString"/> informa só quantidades.</remarks>
public sealed record DocumentoComTabelas
{
    /// <exception cref="ArgumentException">O título está em branco.</exception>
    public DocumentoComTabelas(string titulo, OrientacaoDaPagina orientacao, IReadOnlyList<SecaoDoDocumento> secoes, AssinantesDoDocumento assinantes)
    {
        ExigirTextoVisivel(titulo, nameof(titulo));
        ArgumentNullException.ThrowIfNull(secoes);
        ArgumentNullException.ThrowIfNull(assinantes);

        Titulo = titulo;
        Orientacao = orientacao;
        Secoes = [.. secoes];
        Assinantes = assinantes;
    }

    public string Titulo { get; }

    public OrientacaoDaPagina Orientacao { get; }

    public IReadOnlyList<SecaoDoDocumento> Secoes { get; }

    /// <summary>Aparece no rodapé de cada página e uma vez no fim do documento, com o espaço para o carimbo da assinatura de cada pessoa.</summary>
    public AssinantesDoDocumento Assinantes { get; }

    public override string ToString() => $"{nameof(DocumentoComTabelas)} com {Secoes.Count} seção(ões)";

    /// <summary>
    /// Recusa o texto que não mostraria nada no papel, inclusive o formado só por caracteres invisíveis: o leitor de tela
    /// anunciaria uma célula ou um título vazio.
    /// </summary>
    internal static void ExigirTextoVisivel(string texto, string parametro)
    {
        ArgumentNullException.ThrowIfNull(texto, parametro);

        if (texto.EnumerateRunes().All(Invisivel))
        {
            throw new ArgumentException("O texto do documento não pode estar em branco.", parametro);
        }
    }

    private static bool Invisivel(Rune caractere) =>
        Rune.IsWhiteSpace(caractere) || CaracteresInvisiveis.EhInvisivel(Rune.GetUnicodeCategory(caractere));
}
