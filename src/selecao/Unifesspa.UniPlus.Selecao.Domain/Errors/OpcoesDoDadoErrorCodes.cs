namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro das opções e dos limites de escolhas que o processo configura para um dado.</summary>
public static class OpcoesDoDadoErrorCodes
{
    public const string OrigemDasOpcoesIncompativel = "OpcoesDoDado.OrigemDasOpcoesIncompativel";
    public const string GeridasPeloAtendimentoEspecializado = "OpcoesDoDado.GeridasPeloAtendimentoEspecializado";
    public const string LimitesNaoPermitidos = "OpcoesDoDado.LimitesNaoPermitidos";
    public const string CodigoInvalido = "OpcoesDoDado.CodigoInvalido";
    public const string RotuloInvalido = "OpcoesDoDado.RotuloInvalido";
    public const string CodigoRepetido = "OpcoesDoDado.CodigoRepetido";
    public const string QuantidadeMinimaInvalida = "OpcoesDoDado.QuantidadeMinimaInvalida";
    public const string QuantidadeMaximaInvalida = "OpcoesDoDado.QuantidadeMaximaInvalida";
    public const string QuantidadeMinimaMaiorQueMaxima = "OpcoesDoDado.QuantidadeMinimaMaiorQueMaxima";
    public const string QuantidadeMaximaMaiorQueOpcoes = "OpcoesDoDado.QuantidadeMaximaMaiorQueOpcoes";
    public const string OpcaoAindaReferenciada = "OpcoesDoDado.OpcaoAindaReferenciada";
    public const string ConfiguracaoIncompleta = "OpcoesDoDado.ConfiguracaoIncompleta";
}
