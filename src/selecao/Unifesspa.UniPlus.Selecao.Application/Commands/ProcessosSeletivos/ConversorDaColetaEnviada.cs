namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Entradas;

internal static class ConversorDaColetaEnviada
{
    internal static ItemEnviado ParaEnviado(DadoColetadoInput item) =>
        new(item.DadoCodigo ?? "", item.Ordem, item.PaginaCodigo, item.Regras?.Impedimento is not null);

    internal static GrupoEnviado ParaEnviado(GrupoColetadoInput grupo) => new(grupo.Codigo ?? "", grupo.Ordem, grupo.PaginaCodigo,
        [.. (grupo.Subitens ?? []).Select(static campo => ParaEnviado(campo))]);
}
