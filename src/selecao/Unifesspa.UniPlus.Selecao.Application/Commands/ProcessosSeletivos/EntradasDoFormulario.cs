namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;

/// <summary>O conteúdo gravado do formulário na forma aceita pela escrita.</summary>
internal static class EntradasDoFormulario
{
    internal static IReadOnlyList<GrupoColetadoInput> Grupos(ProcessoSeletivo processo, FormularioProcesso formulario) =>
        [.. processo.GruposColetados
            .Where(g => g.FormularioId == formulario.Id)
            .Select(static g => new GrupoColetadoInput(
                g.Codigo, g.Ordem, g.Rotulo, EntradaDeRegras.ParaEntrada(g.Ocorrencias), EntradaDeRegras.ParaEntrada(g.Regras),
                [.. g.Subitens.Select(Entrada)], g.PaginaCodigo))];

    internal static IReadOnlyList<DadoColetadoInput> Itens(ProcessoSeletivo processo, FormularioProcesso formulario) =>
        [.. processo.DadosColetados.Where(i => i.FormularioId == formulario.Id && i.GrupoColetadoId is null).Select(Entrada)];

    internal static IReadOnlyList<PaginaDoFormularioInput> Paginas(FormularioProcesso formulario) =>
        [.. formulario.Paginas.Select(Entrada)];

    internal static DadoColetadoInput Entrada(DadoColetado dado) =>
        new(dado.DadoCodigo, dado.Ordem, EntradaDeRegras.ParaEntrada(dado.Apresentacao), EntradaDeRegras.ParaEntrada(dado.Regras), dado.PaginaCodigo);

    internal static PaginaDoFormularioInput Entrada(PaginaDoFormulario pagina) =>
        new(pagina.Codigo, pagina.Ordem, pagina.Tipo.Codigo(), new(pagina.Titulo, pagina.Descricao, pagina.Aviso),
            pagina.Bloco?.Codigo(), EntradaDeRegras.ParaEntrada(pagina.Exibicao));
}
