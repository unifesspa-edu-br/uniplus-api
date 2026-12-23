namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Junta, numa só mudança do rascunho, as marcações e o que só a pré-análise grava.</summary>
public static class GravacaoParcial
{
    /// <param name="daPreAnalise">Os pedidos, as retiradas e o parecer preliminar informados.</param>
    /// <param name="contexto">Nulo quando a banca não pede reenvio.</param>
    /// <param name="marcacoesInformadas">Zero só é aceito quando há o que gravar da pré-análise.</param>
    /// <param name="marcar">A aplicação das marcações sobre o rascunho.</param>
    public static Result<MudancaNoRascunho> Aplicar(ConteudoDoRascunho salvo, AlteracoesDaPreAnalise daPreAnalise,
        ContextoDosPedidos? contexto, int marcacoesInformadas, Func<Result<MudancaNoRascunho>> marcar)
    {
        ArgumentNullException.ThrowIfNull(salvo);
        ArgumentNullException.ThrowIfNull(daPreAnalise);
        ArgumentNullException.ThrowIfNull(marcar);
        if (daPreAnalise.Vazia)
        {
            return marcar();
        }

        Result<MudancaNoRascunho> marcadas = marcacoesInformadas > 0
            ? marcar()
            : Result<MudancaNoRascunho>.Success(new(salvo, Mudou: false));
        return Juntar(marcadas, DosPedidos(salvo, daPreAnalise, contexto));
    }

    private static Result<PedidosAplicados> DosPedidos(
        ConteudoDoRascunho salvo, AlteracoesDaPreAnalise daPreAnalise, ContextoDosPedidos? contexto) =>
        contexto is null
            ? Result<PedidosAplicados>.ValidationFailure(
                [new FieldError("pedidos", ConferenciaDaBancaErrors.SomenteNaPreAnalise())])
            : AplicacaoDosPedidos.Aplicar(salvo, daPreAnalise, contexto);

    private static Result<MudancaNoRascunho> Juntar(Result<MudancaNoRascunho> marcadas, Result<PedidosAplicados> pedidos)
    {
        if (marcadas.IsFailure || pedidos.IsFailure)
        {
            return Result<MudancaNoRascunho>.ValidationFailure([.. marcadas.Errors, .. pedidos.Errors]);
        }

        ConteudoDoRascunho conteudo = marcadas.Value!.Conteudo with
        {
            Pedidos = pedidos.Value!.Pedidos,
            ParecerPreliminar = pedidos.Value!.ParecerPreliminar,
        };
        return Result<MudancaNoRascunho>.Success(new(conteudo, marcadas.Value!.Mudou || pedidos.Value!.Mudou));
    }
}
