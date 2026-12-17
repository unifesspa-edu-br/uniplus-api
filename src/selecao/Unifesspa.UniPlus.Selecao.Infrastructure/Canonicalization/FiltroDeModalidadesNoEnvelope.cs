namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As modalidades da convocação que uma banca atende como o envelope as guarda, e se o filtro foi declarado.</summary>
internal readonly record struct FiltroDeModalidadesLido(bool Declarado, IReadOnlyList<ModalidadeDaConvocacaoCopiada> Modalidades)
{
    internal static FiltroDeModalidadesLido Ausente => new(false, []);

    /// <summary>As modalidades quando o filtro foi declarado; nulo quando não foi.</summary>
    internal IReadOnlyList<ModalidadeDaConvocacaoCopiada>? Declaradas => Declarado ? Modalidades : null;
}

/// <summary>
/// O filtro de modalidades da convocação da banca: a marca <c>filtroDeModalidadesDeclarado</c> e a lista
/// <c>modalidadesDaConvocacao</c> com o código e a origem de cada modalidade, em ordem de código e sem repetição. Na versão atual, a ausência é representada por null.
/// </summary>
internal static class FiltroDeModalidadesNoEnvelope
{
    internal static readonly string[] Chaves = ["filtroDeModalidadesDeclarado", "modalidadesDaConvocacao"];

    internal static void Escrever(JsonObject alvo, bool declarado, IEnumerable<ModalidadeDaConvocacaoCopiada> modalidades)
    {
        alvo["filtroDeModalidadesDeclarado"] = declarado;
        alvo["modalidadesDaConvocacao"] = !declarado ? null : new JsonArray([.. modalidades
            .OrderBy(static modalidade => modalidade.Codigo, StringComparer.Ordinal)
            .Select(static modalidade => (JsonNode)new JsonObject { ["codigo"] = modalidade.Codigo, ["origemId"] = modalidade.OrigemId })]);
    }

    internal static FiltroDeModalidadesLido Ler(LeitorEnvelope leitor, JsonObject objeto, string path)
    {
        bool declarado = leitor.Booleano(objeto, "filtroDeModalidadesDeclarado", path);
        if (VersoesDoEnvelope.DeclaraPublicoDasEtapasEModalidadesDasBancas(leitor.SchemaVersion) && objeto["modalidadesDaConvocacao"] is null)
        {
            return declarado ? leitor.Malformado<FiltroDeModalidadesLido>($"{path}.modalidadesDaConvocacao", "a lista declarada não pode ser nula.") : FiltroDeModalidadesLido.Ausente;
        }

        JsonArray array = leitor.Array(objeto, "modalidadesDaConvocacao", path);
        if (VersoesDoEnvelope.DeclaraPublicoDasEtapasEModalidadesDasBancas(leitor.SchemaVersion) && array.Count == 0 && !leitor.Falhou)
        {
            return leitor.Malformado<FiltroDeModalidadesLido>($"{path}.modalidadesDaConvocacao", "a lista de modalidades não pode ser vazia.");
        }
        return LerModalidades(leitor, array, path, declarado);
    }

    private static FiltroDeModalidadesLido LerModalidades(LeitorEnvelope leitor, JsonArray array, string path, bool declarado)
    {
        List<ModalidadeDaConvocacaoCopiada> modalidades = [];
        for (int indice = 0; !leitor.Falhou && indice < array.Count; indice++)
        {
            modalidades.Add(LerModalidade(leitor, leitor.ItemObjeto(array, indice, $"{path}.modalidadesDaConvocacao"), $"{path}.modalidadesDaConvocacao[{indice}]"));
        }

        return leitor.Falhou ? FiltroDeModalidadesLido.Ausente : Conferir(leitor, declarado, modalidades, path);
    }

    private static ModalidadeDaConvocacaoCopiada LerModalidade(LeitorEnvelope leitor, JsonObject item, string path)
    {
        leitor.ExigirChaves(item, path, "codigo", "origemId");
        string codigo = leitor.TextoNaoVazio(item, "codigo", path, LimitesDoEnvelope.ModalidadeCodigo);
        Guid origemId = leitor.Identificador(item, "origemId", path);

        return leitor.Falhou ? null! : ModalidadeDaConvocacaoCopiada.Criar(codigo, origemId);
    }

    private static FiltroDeModalidadesLido Conferir(LeitorEnvelope leitor, bool declarado, List<ModalidadeDaConvocacaoCopiada> modalidades, string path)
    {
        if (!declarado && modalidades.Count > 0)
        {
            return leitor.Malformado<FiltroDeModalidadesLido>($"{path}.modalidadesDaConvocacao", "a lista de modalidades só existe quando o filtro foi declarado.");
        }

        bool emOrdem = modalidades.Zip(modalidades.Skip(1)).All(static par => string.CompareOrdinal(par.First.Codigo, par.Second.Codigo) < 0);

        return emOrdem
            ? new(declarado, modalidades)
            : leitor.Malformado<FiltroDeModalidadesLido>($"{path}.modalidadesDaConvocacao", "os códigos das modalidades devem estar em ordem, sem repetição.");
    }
}
