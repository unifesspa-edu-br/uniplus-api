namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Extensions;

public enum TipoDaParteCitada
{
    Fase,
    Etapa,
}

/// <summary>Uma fase ou etapa identificada pelo nome, pela posição ou pela lista inteira no documento.</summary>
public sealed record FaseOuEtapaCitada
{
    public const string RotuloDasFasesRecusadas = "fases com declaração recusada";
    public const string RotuloDasEtapasRecusadas = "etapas com declaração recusada";

    private enum FormaDaCitacao { PeloNome, PelaPosicao, PelaLista }

    private readonly FormaDaCitacao _forma;

    private FaseOuEtapaCitada(TipoDaParteCitada tipo, string? nome, int? ordem, int? posicaoNoDocumento, bool listaInteira = false)
    {
        _forma = IdentificarForma(nome, ordem, posicaoNoDocumento, listaInteira);
        Tipo = tipo;
        Nome = nome;
        Ordem = ordem;
        PosicaoNoDocumento = posicaoNoDocumento;
    }

    private static FormaDaCitacao IdentificarForma(string? nome, int? ordem, int? posicaoNoDocumento, bool listaInteira)
    {
        if (posicaoNoDocumento is { } valor)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(valor, nameof(posicaoNoDocumento));
        }

        return (listaInteira, nome, ordem, posicaoNoDocumento) switch
        {
            (true, null, null, null) => FormaDaCitacao.PelaLista,
            (false, not null, _, _) => FormaDaCitacao.PeloNome,
            (false, null, _, not null) => FormaDaCitacao.PelaPosicao,
            _ => throw new ArgumentException("Informe o nome ou a posição no documento.", nameof(nome)),
        };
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

    public static FaseOuEtapaCitada ListaDeFasesRecusada() => new(TipoDaParteCitada.Fase, null, null, null, listaInteira: true);

    public static FaseOuEtapaCitada ListaDeEtapasRecusada() => new(TipoDaParteCitada.Etapa, null, null, null, listaInteira: true);

    public static string Eco(string rotulo, IEnumerable<FaseOuEtapaCitada> partes)
    {
        ArgumentNullException.ThrowIfNull(partes);
        string[] citacoes = [.. partes.OrderBy(static parte => parte._forma)
            .ThenBy(static parte => parte.Ordem ?? int.MaxValue)
            .ThenBy(static parte => parte._forma == FormaDaCitacao.PelaPosicao ? parte.PosicaoNoDocumento : null)
            .DistinctBy(static parte => (parte.Tipo, parte.Formatada()))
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

    private string Formatada() => _forma switch
    {
        FormaDaCitacao.PeloNome => $"\"{CaracteresInvisiveis.ParaEco(Nome!, TextoCongelado.TamanhoMaximoEcoado)}\"",
        FormaDaCitacao.PelaPosicao when Tipo == TipoDaParteCitada.Fase => $"fase na posição {PosicaoNoDocumento} da lista de fases do documento",
        FormaDaCitacao.PelaPosicao => $"etapa na posição {PosicaoNoDocumento} da lista de etapas do documento",
        FormaDaCitacao.PelaLista when Tipo == TipoDaParteCitada.Fase => "lista de fases do documento",
        FormaDaCitacao.PelaLista => "lista de etapas do documento",
        _ => throw new InvalidOperationException(),
    };
}
