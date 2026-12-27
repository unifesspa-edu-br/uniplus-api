namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Nota de uma área do ENEM informada na proposta.</summary>
/// <param name="EdicaoCodigo">Código da edição do ENEM.</param>
/// <param name="AreaCodigo">Área do ENEM: REDACAO, CIENCIAS_DA_NATUREZA, CIENCIAS_HUMANAS, LINGUAGENS ou MATEMATICA.</param>
/// <param name="Nota">Nota da área, de zero a mil, com até quatro casas decimais.</param>
/// <param name="Situacao">Situação na prova: PRESENTE ou AUSENTE.</param>
public sealed record NotaInformadaNaProposta(string? EdicaoCodigo, string? AreaCodigo, decimal? Nota, SituacaoDaProvaNoEnem? Situacao)
{
    public override string ToString() => nameof(NotaInformadaNaProposta);
}
