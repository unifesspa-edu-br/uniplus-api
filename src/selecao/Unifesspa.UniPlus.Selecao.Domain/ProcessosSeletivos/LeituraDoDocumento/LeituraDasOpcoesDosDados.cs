namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class LeituraDasOpcoesDosDados
{
    internal static OpcoesDoDado[] Declarar(IReadOnlyList<OpcoesDoDadoNoDocumento> dados) =>
        [.. dados.Where(static dado => !string.IsNullOrWhiteSpace(dado.DadoCodigo)).Select(static dado => new OpcoesDoDado(
            dado.DadoCodigo!, Ler(dado).Adotadas, dado.QuantidadeMinimaDeEscolhas, dado.QuantidadeMaximaDeEscolhas))];

    internal static IEnumerable<ParteRecusada> Recusas(IReadOnlyList<OpcoesDoDadoNoDocumento> dados) =>
        dados.SelectMany(static dado => Ler(dado).Recusadas.Select(opcao => ParteRecusada.DoBloco(
            $"coleta.opcoesDosDados[{dado.PosicaoNoDocumento}].opcoes[{opcao.PosicaoNoDocumento}]",
            opcao.Causa.NoCaminhoDoItem($"coleta.opcoesDosDados[{dado.PosicaoNoDocumento}].opcoes[{opcao.PosicaoNoDocumento}]"))));

    internal static OrigemNoDocumento Origem(IReadOnlyList<OpcoesDoDadoNoDocumento> dados)
    {
        OpcoesDoDadoNoDocumento[] adotados = [.. dados.Where(static dado => !string.IsNullOrWhiteSpace(dado.DadoCodigo))];
        Dictionary<string, IReadOnlyList<int>> posicoes = new(StringComparer.Ordinal)
        {
            ["coleta.opcoesDosDados"] = [.. adotados.Select(static dado => dado.PosicaoNoDocumento)],
        };
        for (int indice = 0; indice < adotados.Length; indice++)
            posicoes[$"coleta.opcoesDosDados[{indice}].opcoes"] = [.. Ler(adotados[indice]).Adotadas.Select(static opcao => opcao.Ordem)];
        return OrigemNoDocumento.DasPosicoes(posicoes);
    }

    private static OpcoesLidas Ler(OpcoesDoDadoNoDocumento dado) =>
        string.IsNullOrWhiteSpace(dado.DadoCodigo) ? OpcoesLidas.Nenhuma : FormaDasOpcoes.Ler(dado.DadoCodigo, dado.Opcoes);
}
