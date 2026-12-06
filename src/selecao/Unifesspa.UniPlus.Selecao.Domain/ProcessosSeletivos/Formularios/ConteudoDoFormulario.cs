namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed record ConteudoDoFormulario(
    string? Titulo,
    IReadOnlyList<PaginaDoFormulario> Paginas,
    IReadOnlyList<DadoColetado> Itens,
    IReadOnlyList<GrupoColetado> Grupos,
    IReadOnlyList<TermoExigidoFormulario> Termos);
