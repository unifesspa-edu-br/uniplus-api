namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Gramática das bancas por versão do envelope e lugar de declaração.</summary>
internal static class ChavesDaBancaNoEnvelope
{
    internal static string[] DaEtapa(string versao) => versao switch
    {
        "0.0.59" => Comuns(),
        // Os campos da distribuição dos cadastros, da sessão, da liberação da declaração, das modalidades atendidas, dos itens de conferência e do impedimento de quem avaliou entram somente nesta forma e são obrigatórios, inclusive quando nulos.
        "0.0.60" or SnapshotPublicacaoCanonicalizer.SchemaVersionAtual => [.. Comuns(), .. ChavesDaDistribuicao, .. SessaoELiberacaoDaBancaNoEnvelope.Chaves, .. ConferenciaDaBancaNoEnvelope.Chaves, ImpedimentoDeQuemAvaliouNoEnvelope.Chave],
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static readonly string[] ChavesDaDistribuicao = ["limiteDeCadastrosPorAvaliador", "formaDeAtribuicaoAosAvaliadores"];

    /// <summary>Se o envelope da versão guarda a distribuição dos cadastros da banca; nas versões que não a guardam, a chave é recusada.</summary>
    internal static bool GuardaAsDeclaracoesOpcionais(string versao) => DaEtapa(versao).Contains(ChavesDaDistribuicao[0], StringComparer.Ordinal);

    internal static string[] DaFase(string versao) => [.. DaEtapa(versao), "candidatosAtendidos"];

    private static string[] Comuns() =>
        [.. TipoDeBancaNoEnvelope.Chaves, "id", "chave", "posicaoNoTipo", "consequenciaDaAusencia", "regraDeDeliberacao"];
}
