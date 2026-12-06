namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Leitura dos dados derivados congelados.
/// </summary>
internal static class LeituraDosDadosDerivados
{
    /// <summary>
    /// Os dados derivados do catálogo, um por código, com o nome, a descrição, o tipo do dado, a quantidade de
    /// valores e a proteção sempre presentes: o bloco é a fonte da conferência da proteção das exigências e do que
    /// a consulta da inscrição diz de cada derivado, e a ausência de um campo não pode virar valor padrão.
    /// </summary>
    internal static Dictionary<string, DadoDerivadoCongelado> LerDadosDerivados(LeitorEnvelope leitor, JsonObject payload)
    {
        Dictionary<string, DadoDerivadoCongelado> dados = new(StringComparer.Ordinal);
        if (leitor.Falhou)
        {
            return dados;
        }

        LerCatalogoDeDados(leitor, leitor.Array(payload, "dadosCalculados", "$"), dados);
        return dados;
    }

    private static void LerCatalogoDeDados(LeitorEnvelope leitor, JsonArray array, Dictionary<string, DadoDerivadoCongelado> dados)
    {
        for (int i = 0; !leitor.Falhou && i < array.Count; i++)
        {
            DadoDerivadoCongelado? dado = LerDadoDerivado(leitor, leitor.ItemObjeto(array, i, "dadosCalculados"), $"dadosCalculados[{i}]");
            if (dado is null || !AdicionarDadoUnico(leitor, dados, dado))
            {
                break;
            }
        }
    }

    private static bool AdicionarDadoUnico(LeitorEnvelope leitor, Dictionary<string, DadoDerivadoCongelado> dados, DadoDerivadoCongelado dado)
    {
        if (dados.TryAdd(dado.Codigo, dado))
        {
            return true;
        }

        leitor.Recusar<object>("Envelope malformado em 'dadosCalculados': um dado aparece mais de uma vez.");
        return false;
    }

    private static DadoDerivadoCongelado? LerDadoDerivado(LeitorEnvelope leitor, JsonObject item, string path)
    {
        leitor.ExigirChaves(
            item, path, "codigo", "nome", "descricao", "componenteExibicao", "tipo", "quantidadeDeValores", "classificacaoProtecao", "hipoteseLegal",
            "finalidadeTratamento");
        DadoDerivadoCongelado? dado = LerCampos(leitor, item, path);
        string? foraDoVocabulario = dado is null ? null : CampoForaDoVocabulario(dado);
        return foraDoVocabulario is null || dado is null
            ? dado
            : leitor.Recusar<DadoDerivadoCongelado?>($"'{path}.{foraDoVocabulario}' fora do vocabulário fechado.");
    }

    private static DadoDerivadoCongelado? LerCampos(LeitorEnvelope leitor, JsonObject item, string path)
    {
        string codigo = leitor.TextoNaoVazio(item, "codigo", path, LimitesDoEnvelope.Dado);
        string nome = leitor.TextoNaoVazio(item, "nome", path, LimitesDoEnvelope.NomeDeCadastro);
        string descricao = leitor.TextoNaoVazio(item, "descricao", path, LimitesDoEnvelope.DescricaoDoDado);
        string? componente = leitor.TextoOpcional(item, "componenteExibicao", path, LimitesDoEnvelope.ComponenteExibicao);
        TipoDoDado dominio = leitor.CodigoDeContrato<TipoDoDado>(item, "tipo", path);
        QuantidadeDeValores cardinalidade = leitor.CodigoDeContrato<QuantidadeDeValores>(item, "quantidadeDeValores", path);
        string classificacao = leitor.TextoNaoVazio(item, "classificacaoProtecao", path, CodigoDaClassificacaoDeProtecao.TamanhoMaximo);
        string hipoteseLegal = leitor.TextoNaoVazio(item, "hipoteseLegal", path, LimitesDoEnvelope.HipoteseLegal);
        string finalidade = leitor.TextoNaoVazio(item, "finalidadeTratamento", path, LimitesDoEnvelope.FinalidadeTratamento);
        return leitor.Falhou
            ? null
            : new DadoDerivadoCongelado(codigo, nome, descricao, componente, dominio, cardinalidade, classificacao, hipoteseLegal, finalidade);
    }

    private static string? CampoForaDoVocabulario(DadoDerivadoCongelado dado) =>
        !ClassificacoesDeProtecao.TryAnalisar(dado.ClassificacaoProtecao, out _) ? "classificacaoProtecao"
        : !CatalogoDe<HipoteseLegalTratamento>.TentarObter(dado.HipoteseLegal, out _) ? "hipoteseLegal"
        : dado.ComponenteExibicao is not null && !CatalogoDe<ComponenteDeExibicao>.TentarObter(dado.ComponenteExibicao, out _) ? "componenteExibicao"
        : null;
}
