namespace Unifesspa.UniPlus.Regras.Errors;

using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Códigos de erro do predicado sobre fatos do candidato que quem o valida precisa distinguir
/// para apontar o campo da recusa: operador ou valor.
/// </summary>
public static class PredicadoDnfErrorCodes
{
    public const string OperadorIncompativelComDominio = "PredicadoDnf.OperadorIncompativelComDominio";
    public const string ValorIncompativelComTipo = "PredicadoDnf.ValorIncompativelComTipo";
    public const string ValorForaDoDominio = "PredicadoDnf.ValorForaDoDominio";
    public const string CondicaoNula = "PredicadoDnf.CondicaoNula";
    public const string FatoDesconhecido = "PredicadoDnf.FatoDesconhecido";
}
