namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Códigos de erro gerais do documento de configuração do processo. Os de forma (<see cref="FormaInvalida"/> é o grupo, e os demais
/// apontam a causa de cada item) são o que o esquema e os limites do formato recusam, antes de qualquer regra de negócio, e impedem
/// salvar. <see cref="ChaveInexistente"/> é a causa geral da chave citada que nenhuma parte do documento tem: não impede salvar, e o campo
/// apontado diz de qual parte se trata.
/// </summary>
public static class DocumentoDaConfiguracaoErrorCodes
{
    public const string FormaInvalida = "DocumentoDaConfiguracao.FormaInvalida";
    public const string CampoDesconhecido = "DocumentoDaConfiguracao.CampoDesconhecido";
    public const string TipoInvalido = "DocumentoDaConfiguracao.TipoInvalido";
    public const string ValorInvalido = "DocumentoDaConfiguracao.ValorInvalido";
    public const string CampoObrigatorioAusente = "DocumentoDaConfiguracao.CampoObrigatorioAusente";
    public const string VersaoDoFormatoNaoSuportada = "DocumentoDaConfiguracao.VersaoDoFormatoNaoSuportada";
    public const string PropriedadeRepetida = "DocumentoDaConfiguracao.PropriedadeRepetida";
    public const string ChaveRepetida = "DocumentoDaConfiguracao.ChaveRepetida";
    public const string ChaveInexistente = "DocumentoDaConfiguracao.ChaveInexistente";
    public const string AcimaDoLimite = "DocumentoDaConfiguracao.AcimaDoLimite";
}
