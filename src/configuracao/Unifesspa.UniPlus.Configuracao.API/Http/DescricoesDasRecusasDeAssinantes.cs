namespace Unifesspa.UniPlus.Configuracao.API.Http;

/// <summary>
/// O que o contrato publicado diz sobre as recusas do cadastro de assinantes e do convite de aceite (ADR-0193): a causa de cada
/// <c>400</c> e <c>409</c>, com o código que a resposta traz.
/// </summary>
internal static class DescricoesDasRecusasDeAssinantes
{
    private const string Prefixo = "uniplus.configuracao.cadastro_de_assinantes.";

    private const string FormasRecusadas =
        "If-Match que não é uma única versão forte: versão fraca, lista ou * (" + Prefixo + "precondicao_malformada).";

    private const string OuGravacaoSimultanea = ", ou houve gravação simultânea por outra operação (uniplus.concorrencia.conflito).";

    private const string CorpoRecusado =
        "Corpo ausente (uniplus.requisicao.corpo_ausente) ou que a API não consegue ler (uniplus.requisicao.malformada)";

    public const string CorpoIlegivel = CorpoRecusado + ".";

    public const string VersaoRecusada = FormasRecusadas;

    public const string CorpoOuVersaoRecusados = CorpoRecusado + ", ou " + FormasRecusadas;

    public const string GravacaoSimultanea = "Gravação simultânea por outra operação (uniplus.concorrencia.conflito).";

    public const string PessoaJaInativa = "O cadastro já está inativo (" + Prefixo + "pessoa_ja_inativa)" + OuGravacaoSimultanea;

    public const string PessoaJaAtiva = "O cadastro já está ativo (" + Prefixo + "pessoa_ja_ativa)" + OuGravacaoSimultanea;

    public const string ConviteSemPendencia =
        "O convite só é reenviado a quem está ativo e com o aceite pendente (" + Prefixo + "convite_sem_pendencia)" + OuGravacaoSimultanea;

    public const string RemocaoDeQuemJaAceitou =
        "Só se remove o cadastro de quem nunca aceitou o papel (" + Prefixo + "remocao_de_quem_ja_aceitou)" + OuGravacaoSimultanea;
}
