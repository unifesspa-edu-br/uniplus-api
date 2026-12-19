namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Códigos de erro da regra de homologação das inscrições que o edital declara na fase. Uma recusa
/// sem mapeamento retorna 400 com <c>uniplus.erro_nao_mapeado</c>; só são mapeadas as recusas
/// que uma rota emite, conforme a ADR-0024.
/// </summary>
public static class HomologacaoDasInscricoesErrorCodes
{
    public const string ItemNaoCorrespondeAoResultado = "HomologacaoDasInscricoes.ItemNaoCorrespondeAoResultado";
    public const string CicloNaoVigente = "HomologacaoDasInscricoes.CicloNaoVigente";
    public const string FaseSemRegra = "HomologacaoDasInscricoes.FaseSemRegra";
    public const string ResultadoNaoDeclarado = "HomologacaoDasInscricoes.ResultadoNaoDeclarado";
    public const string ResultadoPreliminarAusente = "HomologacaoDasInscricoes.ResultadoPreliminarAusente";
    public const string RegraDeRecursoAusente = "HomologacaoDasInscricoes.RegraDeRecursoAusente";
    public const string RecursoDeOutroResultado = "HomologacaoDasInscricoes.RecursoDeOutroResultado";
    public const string CondicaoNaoDisponivel = "HomologacaoDasInscricoes.CondicaoNaoDisponivel";
    public const string EdicaoDoExameInvalida = "HomologacaoDasInscricoes.EdicaoDoExameInvalida";
    public const string EdicaoDoExameNaoDeclarada = "HomologacaoDasInscricoes.EdicaoDoExameNaoDeclarada";
    public const string AlternativaSemCondicao = "HomologacaoDasInscricoes.AlternativaSemCondicao";
    public const string FaseDeImportacaoDoInepNaoAnterior = "HomologacaoDasInscricoes.FaseDeImportacaoDoInepNaoAnterior";
    public const string ConfirmacaoDoInepSemNotaDoEnem = "HomologacaoDasInscricoes.ConfirmacaoDoInepSemNotaDoEnem";

    /// <summary>
    /// Recusa interna da apuração, sem rota: a leitura da evidência do INEP não devolveu a inscrição, que deixou de
    /// estar enviada entre a seleção e a leitura.
    /// </summary>
    public const string EvidenciaDaInscricaoNaoLida = "HomologacaoDasInscricoes.EvidenciaDaInscricaoNaoLida";

    /// <summary>
    /// Recusa interna da apuração, sem rota: a leitura da evidência do INEP devolveu a inscrição sem a evidência de uma
    /// edição que a regra de homologação exige.
    /// </summary>
    public const string EvidenciaDaEdicaoNaoLida = "HomologacaoDasInscricoes.EvidenciaDaEdicaoNaoLida";
}
