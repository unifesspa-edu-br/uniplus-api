namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Lê as opções declaradas de um item pela fábrica do domínio, na ordem enviada, que é a ordem das opções. A opção recusada sai da
/// declaração e não impede as demais nem o item. O código que já apareceu numa opção anterior do mesmo item recusa a ocorrência
/// seguinte, no campo do código; a primeira vale.
/// </summary>
internal static class LeituraDasOpcoesDoItem
{
    private static readonly DomainError CodigoRepetido = new(
        OpcaoDeclaradaFatoErrorCodes.CodigoRepetido, "Cada opção do fato precisa de um código próprio.");

    internal static OpcoesLidas Ler(ItemNoDocumento item)
    {
        if (string.IsNullOrWhiteSpace(item.CodigoDoDado) || item.Opcoes.Count == 0)
        {
            return OpcoesLidas.Nenhuma;
        }

        HashSet<string> jaEscritos = new(StringComparer.Ordinal);
        List<OpcaoDeclaradaFato> adotadas = [];
        RecusaDeUmaParte[] recusadas =
        [
            .. item.Opcoes.SelectMany(opcao => LerUma(item.CodigoDoDado, opcao, jaEscritos, adotadas)
                .Select(recusa => new RecusaDeUmaParte(opcao.PosicaoNoDocumento, opcao.Codigo, recusa))),
        ];

        return new(adotadas, recusadas);
    }

    private static FieldError[] LerUma(string dado, OpcaoNoDocumento opcao, HashSet<string> jaEscritos, List<OpcaoDeclaradaFato> adotadas)
    {
        Result<OpcaoDeclaradaFato> criada = OpcaoDeclaradaFato.Criar(dado, opcao.Codigo, opcao.Rotulo, opcao.PosicaoNoDocumento);
        bool repetida = opcao.Codigo?.Trim() is { Length: > 0 } codigo && !jaEscritos.Add(codigo);
        FieldError[] recusas = [.. criada.Errors, .. repetida ? [new FieldError("codigo", CodigoRepetido)] : Array.Empty<FieldError>()];
        if (recusas.Length == 0)
        {
            adotadas.Add(criada.Value!);
        }

        return recusas;
    }
}
