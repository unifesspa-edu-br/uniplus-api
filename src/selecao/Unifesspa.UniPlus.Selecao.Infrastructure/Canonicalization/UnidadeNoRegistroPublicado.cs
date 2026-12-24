namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A cópia de uma unidade na versão publicada, como o objeto <c>{origemId, codigo, sigla, nome}</c>: a que responde pela fase, com
/// nulo quando a fase não a define, e a que cuida das bancas da etapa, cuja chave é omitida quando a etapa não a declara.
/// </summary>
internal static class UnidadeNoRegistroPublicado
{
    internal const string DasBancas = "unidadeDasBancas";

    internal static string[] ChavesDaEtapa(string versao, JsonObject? etapa) =>
        VersoesDoEnvelope.GuardaAUnidadeDasBancas(versao) && etapa?.ContainsKey(DasBancas) == true ? [DasBancas] : [];

    internal static JsonObject Serializar(UnidadeResponsavelSnapshot unidade) => new()
    {
        ["origemId"] = unidade.OrigemId,
        ["codigo"] = HashCanonicalComputer.NormalizeNfc(unidade.Codigo),
        ["sigla"] = HashCanonicalComputer.NormalizeNfc(unidade.Sigla),
        ["nome"] = HashCanonicalComputer.NormalizeNfc(unidade.Nome),
    };

    internal static void EscreverDasBancas(JsonObject item, EtapaProcesso etapa)
    {
        if (etapa.UnidadeDasBancas is { } unidade)
        {
            item[DasBancas] = Serializar(unidade);
        }
    }

    internal static void LerDasBancas(LeitorEnvelope leitor, JsonObject item, string caminho, EtapaProcesso etapa)
    {
        if (DeclaradaNaEtapa(leitor, item, caminho) is { } unidade)
        {
            etapa.DefinirUnidadeDasBancas(unidade);
        }
    }

    /// <summary>A unidade que a etapa publicada declara para as bancas, ou nulo quando a chave está ausente.</summary>
    internal static UnidadeResponsavelSnapshot? DeclaradaNaEtapa(LeitorEnvelope leitor, JsonObject item, string caminho)
    {
        if (!item.ContainsKey(DasBancas)) return null;

        return item[DasBancas] is null
            ? leitor.Malformado<UnidadeResponsavelSnapshot?>($"{caminho}.{DasBancas}", "esperado um objeto; sem unidade declarada, a chave é omitida.")
            : Ler(leitor, item, DasBancas, caminho);
    }

    internal static UnidadeResponsavelSnapshot? Ler(LeitorEnvelope leitor, JsonObject item, string chave, string pathPai)
    {
        JsonObject? unidade = leitor.ObjetoOpcional(item, chave, pathPai);
        if (unidade is null || leitor.Falhou)
        {
            return null;
        }

        string path = $"{pathPai}.{chave}";
        leitor.ExigirChaves(unidade, path, "origemId", "codigo", "sigla", "nome");
        Guid origemId = leitor.Identificador(unidade, "origemId", path);
        string codigo = leitor.TextoNaoVazio(unidade, "codigo", path, LimitesDoEnvelope.UnidadeAdministradoraCodigo);
        string sigla = leitor.TextoNaoVazio(unidade, "sigla", path, LimitesDoEnvelope.UnidadeAdministradoraSigla);
        string nome = leitor.TextoNaoVazio(unidade, "nome", path, LimitesDoEnvelope.UnidadeAdministradoraNome);
        return leitor.Falhou ? null : new UnidadeResponsavelSnapshot(origemId, codigo, sigla, nome);
    }
}
