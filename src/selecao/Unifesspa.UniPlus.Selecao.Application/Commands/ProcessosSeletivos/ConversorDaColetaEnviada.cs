namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;

internal static class ConversorDaColetaEnviada
{
    internal static ItemEnviado ParaEnviado(DadoColetadoInput item, Impedimento? impedimento) =>
        new(item.DadoCodigo ?? "", item.Ordem, item.PaginaCodigo, impedimento);

    internal static GrupoEnviado ParaEnviado(GrupoColetadoInput grupo) => new(grupo.Codigo ?? "", grupo.Ordem, grupo.PaginaCodigo,
        [.. (grupo.Subitens ?? []).Select(static campo => ParaEnviado(campo, null))]);
}
