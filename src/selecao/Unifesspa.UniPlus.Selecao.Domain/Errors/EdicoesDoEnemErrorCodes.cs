namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro da configuração das edições do ENEM aceitas pelo processo.</summary>
public static class EdicoesDoEnemErrorCodes
{
    public const string AnoDaEdicaoInvalido = "EdicoesDoEnem.AnoDaEdicaoInvalido";
    public const string EdicaoSemLeiaute = "EdicoesDoEnem.EdicaoSemLeiaute";
    public const string QuantidadeMinimaNaoConfiguravel = "EdicoesDoEnem.QuantidadeMinimaNaoConfiguravel";
    public const string ConfiguracaoNaoPermitida = "EdicoesDoEnem.ConfiguracaoNaoPermitida";
}
