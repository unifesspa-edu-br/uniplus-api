namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Uma nota do ENEM como se informa na proposta, ainda não conferida.</summary>
/// <param name="EdicaoCodigo">A edição do ENEM.</param>
/// <param name="AreaCodigo">A área de avaliação.</param>
/// <param name="Nota">A nota corrigida.</param>
/// <param name="Situacao">Se a pessoa fez a prova ou faltou.</param>
public sealed record NotaInformadaNaProposta(string? EdicaoCodigo, string? AreaCodigo, decimal? Nota, SituacaoDaProvaNoEnem? Situacao)
{
    // A nota e a situação da prova são dado pessoal e não aparecem.
    public override string ToString() => $"{nameof(NotaInformadaNaProposta)} {{ EdicaoCodigo = {EdicaoCodigo}, AreaCodigo = {AreaCodigo} }}";
}
