namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

/// <summary>
/// A cópia de um modelo de formulário pronta para o processo: o formulário do código informado
/// — título, páginas, itens, grupos repetíveis e termos já conferidos contra o catálogo — e as derivações que o processo
/// ainda não configura, com o modelo de que partiu (ADR-0061).
/// </summary>
public sealed record CopiaDeModeloDeFormulario(
    CodigoDoFormulario Formulario,
    string? Titulo,
    IReadOnlyList<PaginaDoFormulario> Paginas,
    IReadOnlyList<DadoColetado> Itens,
    IReadOnlyList<GrupoColetado> Grupos,
    IReadOnlyList<TermoExigidoFormulario> Termos,
    IReadOnlyList<ConfiguracaoDerivacaoDado> DerivacoesNovas,
    ModeloDeOrigem Origem)
{
    public CatalogoDosDadosCitados CatalogoDosDados { get; init; } = CatalogoDosDadosCitados.Vazio;
}
