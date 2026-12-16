namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Extensions;

public enum TipoDaParteCitada
{
    Fase,
    Etapa,
}

/// <summary>Uma fase ou etapa identificada pelo nome lido ou pela posição no documento.</summary>
public sealed record FaseOuEtapaCitada
{
    public const string RotuloDasFasesRecusadas = "fases com declaração recusada";
    public const string RotuloDasEtapasRecusadas = "etapas com declaração recusada";

    private FaseOuEtapaCitada(TipoDaParteCitada tipo, string? nome, int? ordem, int? posicaoNoDocumento)
    {
        if (nome is null && posicaoNoDocumento is null)
        {
            throw new ArgumentException("Informe o nome ou a posição no documento.", nameof(nome));
        }

        if (posicaoNoDocumento is { } posicao)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(posicao, nameof(posicaoNoDocumento));
        }

        Tipo = tipo;
        Nome = nome;
        Ordem = ordem;
        PosicaoNoDocumento = posicaoNoDocumento;
    }

    public TipoDaParteCitada Tipo { get; }

    public string? Nome { get; }

    public int? Ordem { get; }

    public int? PosicaoNoDocumento { get; }

    public static FaseOuEtapaCitada DaFase(string? nome, int? ordem = null, int? posicaoNoDocumento = null) =>
        new(TipoDaParteCitada.Fase, nome, ordem, posicaoNoDocumento);

    public static FaseOuEtapaCitada DaEtapa(string? nome, int? ordem = null, int? posicaoNoDocumento = null) =>
        new(TipoDaParteCitada.Etapa, nome, ordem, posicaoNoDocumento);

    public static FaseOuEtapaCitada FaseRecusadaPorInteira(int posicao) => new(TipoDaParteCitada.Fase, null, null, posicao);

    public static FaseOuEtapaCitada EtapaRecusadaPorInteira(int posicao) => new(TipoDaParteCitada.Etapa, null, null, posicao);

    public static string Eco(string rotulo, IEnumerable<FaseOuEtapaCitada> partes)
    {
        ArgumentNullException.ThrowIfNull(partes);
        string[] citacoes = [.. partes.OrderBy(static parte => parte.Nome is null)
            .ThenBy(static parte => parte.Ordem ?? int.MaxValue)
            .ThenBy(static parte => parte.Nome is null ? parte.PosicaoNoDocumento : null)
            .Select(static parte => parte.Formatada())];
        return citacoes.Length == 0 ? string.Empty : $" ({rotulo}: {string.Join("; ", citacoes)})";
    }

    public static string ComParteRecusada(string mensagem, IEnumerable<FaseOuEtapaCitada> partes)
    {
        ArgumentNullException.ThrowIfNull(partes);
        FaseOuEtapaCitada[] distintas = [.. partes.Distinct()];
        return mensagem + Eco(RotuloDasFasesRecusadas, distintas.Where(static parte => parte.Tipo == TipoDaParteCitada.Fase))
            + Eco(RotuloDasEtapasRecusadas, distintas.Where(static parte => parte.Tipo == TipoDaParteCitada.Etapa));
    }

    private string Formatada() => Nome is { } nome
        ? $"\"{CaracteresInvisiveis.ParaEco(nome, TextoCongelado.TamanhoMaximoEcoado)}\""
        : Tipo == TipoDaParteCitada.Fase
            ? $"fase na posição {PosicaoNoDocumento} da lista de fases do documento"
            : $"etapa na posição {PosicaoNoDocumento} da lista de etapas do documento";
}
