namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As chaves da pré-análise da etapa e a etapa produtora do formulário. A partir da 0.0.60 o envelope as guarda e exige as chaves, inclusive
/// nulas; o 0.0.59 as recusa, e a leitura assume as etapas e os formulários sem vínculo.
/// </summary>
internal static class VinculosDaPreAnaliseNoEnvelope
{
    private static readonly string[] ChavesDaEtapa =
        [VinculosDaPreAnalise.CampoDaFaseProdutora, VinculosDaPreAnalise.CampoDaEtapaProdutora, VinculosDaPreAnalise.CampoDaEtapaDePreAnalise];

    internal static string[] DaEtapa(string versao) => VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(versao) ? ChavesDaEtapa : [];

    internal static string[] DaFase(string versao) => VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(versao) ? [VinculosDaPreAnalise.CampoDaEtapaDePreAnalise] : [];

    internal static string? LerDaFase(LeitorEnvelope leitor, JsonObject fase, string caminho) =>
        leitor.Falhou || !VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(leitor.SchemaVersion) ? null : LerChave(leitor, fase, VinculosDaPreAnalise.CampoDaEtapaDePreAnalise, caminho);

    internal static string[] DoFormulario(string versao) => VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(versao) ? [VinculosDaPreAnalise.CampoDaEtapaProdutora] : [];

    internal static void Escrever(JsonObject etapa, VinculosDaPreAnalise vinculos)
    {
        etapa[VinculosDaPreAnalise.CampoDaFaseProdutora] = vinculos.FaseProdutoraChave;
        etapa[VinculosDaPreAnalise.CampoDaEtapaProdutora] = vinculos.EtapaProdutoraChave;
        etapa[VinculosDaPreAnalise.CampoDaEtapaDePreAnalise] = vinculos.EtapaDePreAnaliseChave;
    }

    internal static void EscreverDoFormulario(JsonObject formulario, string? etapaProdutoraChave) =>
        formulario[VinculosDaPreAnalise.CampoDaEtapaProdutora] = etapaProdutoraChave;

    internal static VinculosDaPreAnalise Ler(LeitorEnvelope leitor, JsonObject etapa, string caminho) =>
        leitor.Falhou || !VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(leitor.SchemaVersion)
            ? VinculosDaPreAnalise.Nenhum
            : new(
                LerChave(leitor, etapa, VinculosDaPreAnalise.CampoDaFaseProdutora, caminho),
                LerChave(leitor, etapa, VinculosDaPreAnalise.CampoDaEtapaProdutora, caminho),
                LerChave(leitor, etapa, VinculosDaPreAnalise.CampoDaEtapaDePreAnalise, caminho));

    internal static string? LerDoFormulario(LeitorEnvelope leitor, JsonObject formulario, string caminho) =>
        leitor.Falhou || !VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(leitor.SchemaVersion) ? null : LerChave(leitor, formulario, VinculosDaPreAnalise.CampoDaEtapaProdutora, caminho);

    private static string? LerChave(LeitorEnvelope leitor, JsonObject objeto, string campo, string caminho) =>
        leitor.TextoOpcionalNaoVazio(objeto, campo, caminho, ChaveLocal.ComprimentoMaximo);
}
