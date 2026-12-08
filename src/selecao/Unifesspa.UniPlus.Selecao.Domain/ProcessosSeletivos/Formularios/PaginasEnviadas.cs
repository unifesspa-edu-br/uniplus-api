namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed record PaginasEnviadas(IReadOnlyList<PaginaEnviada> PorPosicao, IReadOnlyList<RegraNaoDeclarada> NaoMontadas)
{
    public IReadOnlyList<PaginaDoFormulario> Montadas => [.. PorPosicao.Select(static p => p.Pagina).OfType<PaginaDoFormulario>()];
    public static PaginasEnviadas TodasMontadas(IReadOnlyList<PaginaDoFormulario> paginas) => new([.. paginas.Select(PaginaEnviada.Montada)], []);
}
