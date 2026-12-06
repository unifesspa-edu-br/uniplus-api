namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

/// <summary>
/// As escolhas que toda exigência de documento deve trazer no documento de configuração: o esquema
/// recusa a exigência que as omite.
/// </summary>
internal static class EscolhasDaExigenciaDeTeste
{
    internal const string Json = "\"obrigatorio\": true";
    internal const string RequisitosJson = "\"prazoDeEmissao\": { \"escolha\": \"SEM_PRAZO\" }, \"validade\": { \"escolha\": \"NAO_EXIGE_DOCUMENTO_VALIDO\" }";
}
