namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que um cálculo da classificação registrou sobre uma pessoa candidata num curso, de onde sai a situação dela nesse curso.</summary>
public sealed record ConclusaoNoCurso
{
    public required bool Eliminada { get; init; }
    public required bool TemVagaNoCurso { get; init; }
    public required bool EmDisputaPelaUltimaVaga { get; init; }

    /// <summary>Tem colocação na lista de espera de alguma modalidade do curso.</summary>
    public required bool EsperaVaga { get; init; }

    public required bool TemVagaEmOutroCurso { get; init; }

    /// <summary>Falso quando o cálculo parou por empate, em qualquer curso.</summary>
    public required bool CalculoConcluido { get; init; }

    /// <summary>A primeira que se aplica, na ordem de <see cref="SituacaoNoCurso"/>.</summary>
    public SituacaoNoCurso Situacao => this switch
    {
        { Eliminada: true } => SituacaoNoCurso.Eliminada,
        { TemVagaNoCurso: true } => SituacaoNoCurso.Classificada,
        { EmDisputaPelaUltimaVaga: true } => SituacaoNoCurso.EmDisputa,
        { EsperaVaga: true } => SituacaoNoCurso.ListaDeEspera,
        { TemVagaEmOutroCurso: true } => SituacaoNoCurso.ClassificadaEmOutroCurso,
        { CalculoConcluido: false } => SituacaoNoCurso.ResultadoNaoDefinido,
        _ => SituacaoNoCurso.NaoClassificada,
    };

    /// <summary>Sem a situação, que é dado pessoal e não pode sair em registro nem em mensagem.</summary>
    public override string ToString() => nameof(ConclusaoNoCurso);
}
