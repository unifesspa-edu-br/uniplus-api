namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a convocação define para quem preenche um formulário dela.</summary>
/// <param name="Id">A convocação.</param>
/// <param name="VersaoConfiguracaoId">A versão do edital fixada na chamada.</param>
/// <param name="FaseChave">A fase da chamada.</param>
/// <param name="Modalidade">A modalidade em que a pessoa foi convocada.</param>
public sealed record ConvocacaoDoPreenchimento(
    Guid Id, Guid VersaoConfiguracaoId, string FaseChave, ModalidadeDoPreenchimento Modalidade);

/// <summary>A modalidade em que a pessoa foi convocada, com o nome que a chamada publicou.</summary>
public sealed record ModalidadeDoPreenchimento(string Codigo, string Nome);
