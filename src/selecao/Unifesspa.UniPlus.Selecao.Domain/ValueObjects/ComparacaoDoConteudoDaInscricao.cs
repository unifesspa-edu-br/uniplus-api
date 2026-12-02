namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class ComparacaoDoConteudoDaInscricao(IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes)
{
    public bool MesmoConteudo(PreenchimentoDoCandidato primeiro, PreenchimentoDoCandidato segundo)
    {
        ArgumentNullException.ThrowIfNull(primeiro);
        ArgumentNullException.ThrowIfNull(segundo);
        return primeiro.Opcoes == segundo.Opcoes && primeiro.Aceites.SequenceEqual(segundo.Aceites)
            && RespostasAlteradas(primeiro.Respostas, segundo.Respostas).Count == 0 && GruposIguais(primeiro.Grupos, segundo.Grupos);
    }

    public HashSet<string> RespostasAlteradas(IReadOnlyDictionary<string, JsonElement> primeiras, IReadOnlyDictionary<string, JsonElement> segundas)
    {
        ArgumentNullException.ThrowIfNull(primeiras);
        ArgumentNullException.ThrowIfNull(segundas);
        return primeiras.Keys.Concat(segundas.Keys).Where(codigo => !RespostaIgual(codigo, primeiras, segundas)).ToHashSet(StringComparer.Ordinal);
    }

    private bool RespostaIgual(string codigo, IReadOnlyDictionary<string, JsonElement> primeiras, IReadOnlyDictionary<string, JsonElement> segundas)
    {
        bool existePrimeira = primeiras.TryGetValue(codigo, out JsonElement primeira) && !ListaVazia(codigo, primeira);
        bool existeSegunda = segundas.TryGetValue(codigo, out JsonElement segunda) && !ListaVazia(codigo, segunda);
        return existePrimeira == existeSegunda && (!existePrimeira || ValoresIguais(codigo, primeira, segunda));
    }

    private bool ListaVazia(string codigo, JsonElement valor) => definicoes.GetValueOrDefault(codigo) is { Multivalorado: true, Tipo: TipoDoValorDeResposta.Opcao }
        && valor.ValueKind == JsonValueKind.Array && valor.GetArrayLength() == 0;

    private bool ValoresIguais(string codigo, JsonElement primeiro, JsonElement segundo)
    {
        DefinicaoDaResposta? definicao = definicoes.GetValueOrDefault(codigo);
        primeiro = Normalizar(primeiro, definicao);
        segundo = Normalizar(segundo, definicao);
        return primeiro.ValueKind == JsonValueKind.Number && segundo.ValueKind == JsonValueKind.Number
            && primeiro.TryGetDecimal(out decimal a) && segundo.TryGetDecimal(out decimal b) ? a == b : JsonElement.DeepEquals(primeiro, segundo);
    }

    private static JsonElement Normalizar(JsonElement valor, DefinicaoDaResposta? definicao)
    {
        if (definicao is null) return valor;
        if (definicao.EhMunicipio) return ValorDeMunicipio.ComoCodigo(valor);
        if (definicao.Tipo == TipoDoValorDeResposta.Endereco && EnderecoDeclarado.TentarLer(valor, out EnderecoDeclarado endereco))
            return (endereco with { CidadeNome = null, Cep = endereco.CepSomenteDigitos ?? endereco.Cep }).ParaJson();
        return definicao.NaFormaCanonica(valor);
    }

    private bool GruposIguais(IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> primeiros,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> segundos)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> comOcorrencias = GruposComOcorrencia(primeiros);
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> outros = GruposComOcorrencia(segundos);
        return comOcorrencias.Count == outros.Count && comOcorrencias.All(g => outros.TryGetValue(g.Key, out IReadOnlyList<OcorrenciaDeGrupoInscricao>? ocorrencias)
            && OcorrenciasIguais(g.Value, ocorrencias));
    }

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> GruposComOcorrencia(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos) =>
        grupos.Where(g => g.Value.Count > 0).ToDictionary(g => g.Key, g => g.Value, StringComparer.Ordinal);

    private bool OcorrenciasIguais(IReadOnlyList<OcorrenciaDeGrupoInscricao> primeiras, IReadOnlyList<OcorrenciaDeGrupoInscricao> segundas) =>
        primeiras.Count == segundas.Count && primeiras.Zip(segundas).All(par => par.First.Id == par.Second.Id
            && RespostasAlteradas(par.First.Respostas, par.Second.Respostas).Count == 0);
}
