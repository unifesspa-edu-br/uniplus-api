namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Códigos de erro da regra de homologação das inscrições que o edital declara na fase. Constantes, e
/// não literais repetidos no domínio e no registro de erros da API: um código escrito duas vezes
/// diverge na primeira correção de grafia, e o mapeamento órfão só apareceria como <c>500</c>.
/// </summary>
public static class HomologacaoDasInscricoesErrorCodes
{
    public const string ItemNaoCorrespondeAoResultado = "HomologacaoDasInscricoes.ItemNaoCorrespondeAoResultado";
    public const string CicloNaoVigente = "HomologacaoDasInscricoes.CicloNaoVigente";
    public const string EnquadramentoAindaNaoApurado = "HomologacaoDasInscricoes.EnquadramentoAindaNaoApurado";
    public const string FaseSemRegra = "HomologacaoDasInscricoes.FaseSemRegra";
    public const string ResultadoNaoUnico = "HomologacaoDasInscricoes.ResultadoNaoUnico";
    public const string ResultadoNaoDeclarado = "HomologacaoDasInscricoes.ResultadoNaoDeclarado";
    public const string CondicaoNaoDisponivel = "HomologacaoDasInscricoes.CondicaoNaoDisponivel";
    public const string EdicaoDoExameInvalida = "HomologacaoDasInscricoes.EdicaoDoExameInvalida";
    public const string EdicaoDoExameNaoDeclarada = "HomologacaoDasInscricoes.EdicaoDoExameNaoDeclarada";
    public const string AlternativaSemCondicao = "HomologacaoDasInscricoes.AlternativaSemCondicao";
    public const string ConfirmacaoDoInepAusente = "HomologacaoDasInscricoes.ConfirmacaoDoInepAusente";
    public const string ConfirmacaoDoInepSemNotaDoEnem = "HomologacaoDasInscricoes.ConfirmacaoDoInepSemNotaDoEnem";
}
