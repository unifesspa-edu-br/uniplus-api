namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Enums;
using Domain.ProcessosSeletivos.Retificacao;

using Kernel.Results;

using Services;

/// <summary>
/// Lê os ciclos novos que o pedido de retificação declara e confere a forma de cada um, sem consultar o processo: a recusa
/// aponta o item pela posição que ele tem no pedido, e todas as recusas de forma saem juntas (ADR-0125). Ausente, nulo e
/// vazio são o mesmo pedido: nenhum ciclo novo.
/// </summary>
internal static class CiclosNovosDoPedido
{
    /// <summary>A quantidade máxima de itens no pedido.</summary>
    public const int Maximo = 100;

    private const string Campo = "ciclosNovos";

    public static Result<CiclosNovosDeclarados> Ler(IReadOnlyList<CicloNovoNoPedido?>? pedidos)
    {
        if (pedidos is null || pedidos.Count == 0)
        {
            return Result<CiclosNovosDeclarados>.Success(CiclosNovosDeclarados.Nenhum);
        }

        return pedidos.Count > Maximo
            ? Result<CiclosNovosDeclarados>.ValidationFailure([new FieldError(Campo, new DomainError(
                CodigosDeValidacao.Tamanho, $"Declare no máximo {Maximo} ciclos novos por retificação."))])
            : LerOsItens(pedidos);
    }

    // A forma de cada item e a repetição entre os itens de forma válida se acumulam, cada uma na posição que o item tem no pedido.
    private static Result<CiclosNovosDeclarados> LerOsItens(IReadOnlyList<CicloNovoNoPedido?> pedidos)
    {
        Result<CicloNovoDeclarado>[] itens = [.. pedidos.Select(static (pedido, posicao) => LerItem(posicao, pedido))];
        Result<CiclosNovosDeclarados> declarados = CiclosNovosDeclarados.Criar([.. itens.Where(static item => item.IsSuccess).Select(static item => item.Value!)]);
        FieldError[] recusas = [.. itens.SelectMany(static item => item.Errors), .. declarados.Errors];

        return recusas.Length > 0 ? Result<CiclosNovosDeclarados>.ValidationFailure(recusas) : declarados;
    }

    private static Result<CicloNovoDeclarado> LerItem(int posicao, CicloNovoNoPedido? pedido) =>
        pedido is null
            ? Result<CicloNovoDeclarado>.ValidationFailure([new FieldError(CicloNovoDeclarado.CaminhoDoItem(posicao), new DomainError(
                CodigosDeValidacao.Obrigatorio, "O item do ciclo novo não pode ser nulo: informe o lugar, o tipo de ato e o papel."))])
            : CicloNovoDeclarado.Criar(
                posicao, pedido.FaseChave, pedido.EtapaChave, pedido.AtoCodigo, CodigoLidoDoPedido.Ler<PapelDaPublicacaoPrevista>(pedido.Papel));
}
