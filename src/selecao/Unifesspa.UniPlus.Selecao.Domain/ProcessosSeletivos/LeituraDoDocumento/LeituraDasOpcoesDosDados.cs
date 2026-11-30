namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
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

    private static OpcoesLidas Ler(OpcoesDoDadoNoDocumento dado)
    {
        if (string.IsNullOrWhiteSpace(dado.DadoCodigo)) return OpcoesLidas.Nenhuma;
        List<OpcaoDoDado> adotadas = [];
        List<RecusaDeUmaParte> recusadas = [];
        foreach (OpcaoNoDocumento opcao in dado.Opcoes)
            LerUma(dado.DadoCodigo, opcao, adotadas, recusadas);
        return new(adotadas, recusadas);
    }

    private static void LerUma(string dado, OpcaoNoDocumento opcao, List<OpcaoDoDado> adotadas, List<RecusaDeUmaParte> recusadas)
    {
        Result<OpcaoDoDado> criada = OpcaoDoDado.Criar(dado, opcao.Codigo, opcao.Rotulo, opcao.PosicaoNoDocumento);
        recusadas.AddRange(criada.Errors.Select(erro => new RecusaDeUmaParte(opcao.PosicaoNoDocumento, opcao.Codigo, erro)));
        if (criada.IsSuccess) adotadas.Add(criada.Value!);
        else if (!criada.Errors.Any(erro => erro.Error.Code == OpcoesDoDadoErrorCodes.CodigoInvalido))
            adotadas.Add(OpcaoDoDado.Criar(dado, opcao.Codigo, "-", opcao.PosicaoNoDocumento).Value!);
    }
}
