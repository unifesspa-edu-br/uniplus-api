namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que os votos registrados permitem. Não diz se a votação está encerrada.</summary>
internal abstract record ResultadoDaContagem;

/// <summary>O quórum da banca ainda não foi atingido.</summary>
/// <param name="Quantidade">Quantos votos faltam para o quórum.</param>
internal sealed record FaltamVotos(int Quantidade) : ResultadoDaContagem;

/// <summary>
/// Há empate, ou nenhum sentido tem a maioria exigida, e falta o voto que desempata: o da presidência, ou o do vice que a
/// substitui.
/// </summary>
internal sealed record FaltaVotoDaPresidencia : ResultadoDaContagem;

/// <summary>
/// Há quórum, a votação não chega a um sentido (falta a maioria ou a unanimidade exigida) e a regra manda votar de novo: o voto
/// da presidência não desempata.
/// </summary>
internal sealed record ExigeNovaVotacao : ResultadoDaContagem;

/// <summary>Com os votos registrados há um sentido apurado. Um voto novo ainda pode mudá-lo.</summary>
/// <param name="Sentido">O sentido apurado.</param>
internal sealed record SentidoApurado(SentidoDoMotivo Sentido) : ResultadoDaContagem
{
    /// <summary>Se o sentido saiu do voto que desempata, por nenhum deles ter a maioria exigida.</summary>
    public bool PorDesempate { get; init; }

    /// <summary>
    /// Se o sentido saiu do que o edital declara para quando não há unanimidade, e não dos votos, que se dividiram.
    /// </summary>
    public bool PelaRegraSemUnanimidade { get; init; }
}
