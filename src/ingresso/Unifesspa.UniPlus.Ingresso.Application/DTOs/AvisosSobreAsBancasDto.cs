namespace Unifesspa.UniPlus.Ingresso.Application.DTOs;

using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// As análises que não têm banca para as pessoas da chamada. É aviso: não impede a publicação e não diz de quem se trata. A etapa que
/// depende de resposta da inscrição conta como análise por que as pessoas podem passar.
/// </summary>
/// <param name="AnalisesSemBancaPrevista">Nenhuma banca do edital atende alguma das modalidades convocadas.</param>
/// <param name="AnalisesSemBancaPronta">Nenhuma das bancas que atendem a modalidade está confirmada, completa e não encerrada.</param>
public sealed record AvisosSobreAsBancasDto(
    IReadOnlyList<AnaliseSemBancaDto> AnalisesSemBancaPrevista, IReadOnlyList<AnaliseSemBancaDto> AnalisesSemBancaPronta)
{
    internal static AvisosSobreAsBancasDto? De(AnalisesSemBanca? analises) => analises is null
        ? null
        : new(Projetar(analises.SemBancaPrevista), Projetar(analises.SemBancaPronta));

    private static AnaliseSemBancaDto[] Projetar(IReadOnlyList<AnaliseSemBanca> analises) =>
        [.. analises.Select(static analise => new AnaliseSemBancaDto(analise.EtapaId, analise.Rotulo))];
}

/// <summary>Uma análise sem banca.</summary>
/// <param name="EtapaId">A etapa em que a análise acontece; nula quando ela acontece na própria fase.</param>
/// <param name="Rotulo">O nome do tipo de banca, como o edital o publicou.</param>
public sealed record AnaliseSemBancaDto(Guid? EtapaId, string Rotulo);
