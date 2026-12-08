namespace Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Os atributos reconhecidos de uma página enviada.</summary>
public sealed record PaginaLidaNaEstrutura(string? Codigo, int? Ordem, TipoPaginaFormulario? Tipo, BlocoSistema? Bloco)
{
    public static PaginaLidaNaEstrutura Nula { get; } = new(null, null, null, null);

    public static PaginaLidaNaEstrutura DaEntrada(string? codigo, int? ordem, TipoPaginaFormulario? tipo, BlocoSistema? bloco) =>
        new(FormaDaPagina.CodigoTemFormaValida(codigo) ? codigo : null, FormaDaPagina.OrdemTemFormaValida(ordem) ? ordem : null, tipo, tipo is null ? null : bloco);
}
