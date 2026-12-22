namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Gramática das bancas por versão do envelope e lugar de declaração.</summary>
internal static class ChavesDaBancaNoEnvelope
{
    internal static string[] DaEtapa(string versao) => VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(versao)
        ? [.. Comuns(), .. ChavesDaDistribuicao, .. SessaoELiberacaoDaBancaNoEnvelope.Chaves, .. ConferenciaDaBancaNoEnvelope.Chaves, ImpedimentoDeQuemAvaliouNoEnvelope.Chave, .. DoRecurso(versao)]
        : Comuns();

    internal static readonly string[] ChavesDaDistribuicao = ["limiteDeCadastrosPorAvaliador", "formaDeAtribuicaoAosAvaliadores"];

    internal static string[] DaFase(string versao) => [.. DaEtapa(versao), "candidatosAtendidos"];

    private static string[] DoRecurso(string versao) =>
        VersoesDoEnvelope.DeclaraOCriterioDeAtribuicaoDoRecurso(versao) ? [DistribuicaoDaBancaNoEnvelope.ChaveDoCriterio] : [];

    private static string[] Comuns() =>
        [.. TipoDeBancaNoEnvelope.Chaves, "id", "chave", "posicaoNoTipo", "consequenciaDaAusencia", "regraDeDeliberacao"];
}
