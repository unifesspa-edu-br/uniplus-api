namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Uma página enviada, montada ou representada pelos atributos reconhecidos.</summary>
public sealed record PaginaEnviada
{
    private PaginaEnviada(PaginaDoFormulario? pagina, PaginaLidaNaEstrutura naEstrutura) => (Pagina, NaEstrutura) = (pagina, naEstrutura);
    public PaginaDoFormulario? Pagina { get; }
    public PaginaLidaNaEstrutura NaEstrutura { get; }
    public static PaginaEnviada Montada(PaginaDoFormulario pagina)
    {
        ArgumentNullException.ThrowIfNull(pagina);
        return new(pagina, PaginaLidaNaEstrutura.DaEntrada(pagina.Codigo, pagina.Ordem, pagina.Estrutura.Tipo, pagina.Estrutura.Bloco));
    }
    public static PaginaEnviada NaoMontada(PaginaLidaNaEstrutura estrutura) => new(null, estrutura);
}
