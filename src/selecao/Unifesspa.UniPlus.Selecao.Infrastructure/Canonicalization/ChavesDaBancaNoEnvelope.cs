namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Gramática das bancas por versão do envelope e lugar de declaração.</summary>
internal static class ChavesDaBancaNoEnvelope
{
    internal static string[] DaEtapa(string versao) => versao switch
    {
        "0.0.59" => Comuns(),
        // Os campos novos da banca entram somente nesta forma e serão obrigatórios, inclusive quando nulos.
        "0.0.60" => Comuns(),
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static string[] DaFase(string versao) => [.. DaEtapa(versao), "candidatosAtendidos"];

    private static string[] Comuns() =>
        [.. TipoDeBancaNoEnvelope.Chaves, "id", "chave", "posicaoNoTipo", "consequenciaDaAusencia", "regraDeDeliberacao"];
}
