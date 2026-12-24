namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Diagnostics.CodeAnalysis;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

/// <summary>Uma pessoa candidata num curso, como na lista do curso, com as edições do ENEM que o cálculo comparou para dar a nota dela.</summary>
public sealed record DetalheDaPessoaDoCalculoDto : PessoaDoCalculoDto
{
    public DetalheDaPessoaDoCalculoDto()
    {
    }

    [SetsRequiredMembers]
    private DetalheDaPessoaDoCalculoDto(PessoaDoCalculoDto naLista, IReadOnlyList<EdicaoDaPessoaNoCalculoDto> edicoes)
        : base(naLista) => Edicoes = edicoes;

    /// <summary>Uma por edição do ENEM que a pessoa indicou, em ordem de edição, inclusive as eliminadas e as sem resultado.</summary>
    public required IReadOnlyList<EdicaoDaPessoaNoCalculoDto> Edicoes { get; init; }

    internal static DetalheDaPessoaDoCalculoDto De(PessoaDoCalculoDto naLista, IReadOnlyList<EdicaoDaPessoaNoCalculoDto> edicoes) => new(naLista, edicoes);

    /// <summary>Sem as notas, que também são dado pessoal.</summary>
    public override string ToString() => base.ToString();
}

/// <summary>Uma edição do ENEM que o cálculo comparou para dar a nota da pessoa no curso.</summary>
public sealed record EdicaoDaPessoaNoCalculoDto
{
    public required string Edicao { get; init; }
    public required CodigoComRotulo<SituacaoDaEdicaoComparada> Situacao { get; init; }

    /// <summary>O valor com que a edição foi comparada, já com o acréscimo de quem o tem. A edição eliminada também o tem; nulo só na sem resultado.</summary>
    public required decimal? Valor { get; init; }

    /// <summary>Igual ao valor para quem não tem o acréscimo; nulo só na edição sem resultado.</summary>
    public required decimal? ValorSemAcrescimo { get; init; }

    /// <summary>As cinco áreas do ENEM; vazia na edição sem resultado.</summary>
    public required IReadOnlyList<NotaDaAreaNoCalculoDto> NotasDasAreas { get; init; }

    /// <summary>Se é a edição que deu a nota da pessoa no curso. Nenhuma é usada quando a pessoa foi eliminada.</summary>
    public required bool Usada { get; init; }

    /// <summary>Por que esta foi a edição usada; nulo nas demais.</summary>
    public required CodigoComRotulo<MotivoDaEscolhaDaEdicao>? MotivoDaEscolha { get; init; }

    /// <summary>A área que decidiu entre edições com a mesma nota; nula quando o motivo da escolha é outro.</summary>
    public required AreaDoEnemNoCalculoDto? AreaDoDesempate { get; init; }

    /// <summary>Se o zero da Redação vem da ausência nessa prova, e não de uma nota obtida.</summary>
    public required bool ZeroPorAusencia { get; init; }

    /// <summary>Por que a edição não serviu, na mesma ordem das causas da eliminação; vazia na edição válida.</summary>
    public required IReadOnlyList<CausaDaEliminacaoDto> Causas { get; init; }

    /// <summary>Sem as notas, que são dado pessoal.</summary>
    public override string ToString() => $"{nameof(EdicaoDaPessoaNoCalculoDto)} {Edicao}";
}

/// <param name="Nota">Zero para quem faltou à prova da área.</param>
/// <param name="Presente">Se a pessoa fez a prova da área.</param>
public sealed record NotaDaAreaNoCalculoDto(AreaDoEnemNoCalculoDto Area, decimal Nota, bool Presente)
{
    public override string ToString() => $"{nameof(NotaDaAreaNoCalculoDto)} {Area.Codigo}";
}
