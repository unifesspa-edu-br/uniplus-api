namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Gramática das bancas por versão do envelope e lugar de declaração.</summary>
internal static class ChavesDaBancaNoEnvelope
{
    internal static string[] DaEtapa(string versao) => VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0068(versao)
        ? [.. DaEtapa(VersoesDoEnvelope.Versao0067), "criterioDeAtribuicaoDoRecurso", "presidenciaPodeRedesignarAnalise", "presidenciaPodeRedesignarRecurso", "bancaQueJulgaORecurso"]
        : VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(versao)
        ? [.. Comuns(), .. ChavesDaDistribuicao, .. SessaoELiberacaoDaBancaNoEnvelope.Chaves, .. ConferenciaDaBancaNoEnvelope.Chaves, ImpedimentoDeQuemAvaliouNoEnvelope.Chave]
        : Comuns();

    internal static readonly string[] ChavesDaDistribuicao = ["limiteDeCadastrosPorAvaliador", "formaDeAtribuicaoAosAvaliadores"];

    internal static string[] DaFase(string versao) => [.. DaEtapa(versao), "candidatosAtendidos"];

    private static string[] Comuns() =>
        [.. TipoDeBancaNoEnvelope.Chaves, "id", "chave", "posicaoNoTipo", "consequenciaDaAusencia", "regraDeDeliberacao"];
}
