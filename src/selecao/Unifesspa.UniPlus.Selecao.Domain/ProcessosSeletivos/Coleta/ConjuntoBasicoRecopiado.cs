namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>O conjunto conferido e as posições do conteúdo que permanece no formulário.</summary>
/// <param name="Formulario">O formulário que guarda o conjunto básico.</param>
/// <param name="Itens">Todos os itens do conjunto atual, já criados e conferidos com o catálogo.</param>
/// <param name="OrdensDosItens">A ordem final dos itens do autor, por código do dado.</param>
/// <param name="OrdensDosGrupos">A ordem final dos grupos do autor, por código.</param>
/// <param name="Secao">A seção reservada conforme o conjunto atual.</param>
/// <param name="OrdensDasPaginas">A ordem final das outras páginas, por código.</param>
public sealed record ConjuntoBasicoRecopiado(
    CodigoDoFormulario Formulario,
    IReadOnlyList<DadoColetado> Itens,
    IReadOnlyDictionary<string, int> OrdensDosItens,
    IReadOnlyDictionary<string, int> OrdensDosGrupos,
    PaginaDoFormulario Secao,
    IReadOnlyDictionary<string, int> OrdensDasPaginas,
    CatalogoDosDadosCitados Catalogo);
