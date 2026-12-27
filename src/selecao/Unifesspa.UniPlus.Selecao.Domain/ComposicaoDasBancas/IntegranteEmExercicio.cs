namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Quem atua na banca num instante e a função que exerce nele, que na substituição difere da função designada.</summary>
/// <param name="DesignacaoId">A designação da pessoa na banca.</param>
/// <param name="Nome">O nome gravado na designação; nulo quando não foi informado.</param>
/// <param name="Funcao">A função exercida no instante.</param>
internal sealed record IntegranteEmExercicio(Guid DesignacaoId, string? Nome, FuncaoNaBanca Funcao);
