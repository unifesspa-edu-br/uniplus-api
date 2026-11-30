namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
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

    private static OpcoesLidas Ler(OpcoesDoDadoNoDocumento dado) =>
        LeituraDasOpcoesDoItem.Ler(new ItemNoDocumento(0, dado.DadoCodigo, null, null) { Opcoes = dado.Opcoes });
}
