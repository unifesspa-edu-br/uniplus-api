namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// A regra de divisão de votos da etapa, em uma chave própria com o rótulo congelado ao lado do código. A chave só existe no envelope
/// 0.0.60, onde é obrigatória e leva null quando a etapa não a declara; no 0.0.59 ela é recusada.
/// </summary>
internal static class RegraDeDivisaoDeVotosNoEnvelope
{
    internal const string Chave = "regraDeDivisaoDeVotos";

    internal static string[] ChavesDaVersao(string versao) => versao switch
    {
        "0.0.59" => [],
        "0.0.60" or SnapshotPublicacaoCanonicalizer.SchemaVersionAtual => [Chave],
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static void Escrever(JsonObject etapa, RegraDeDivisaoDeVotos? regra)
    {
        etapa[Chave] = regra?.Codigo();
        ContextoDosRotulos.Acrescentar(etapa, Chave, regra);
    }

    /// <summary>Lê a regra que a versão do envelope guarda e a adota na etapa; devolve a etapa, ou nulo quando a leitura falhou.</summary>
    internal static EtapaProcesso? Declarar(LeitorEnvelope leitor, EtapaProcesso etapa, JsonObject item, string caminho)
    {
        if (ChavesDaVersao(leitor.SchemaVersion).Length == 0)
        {
            return etapa;
        }

        RegraDeDivisaoDeVotos? regra = leitor.CodigoDeContratoOpcional<RegraDeDivisaoDeVotos>(item, Chave, caminho);
        if (leitor.Falhou)
        {
            return null;
        }

        etapa.AdotarRegraDeDivisaoDeVotos(regra);

        return etapa;
    }
}
