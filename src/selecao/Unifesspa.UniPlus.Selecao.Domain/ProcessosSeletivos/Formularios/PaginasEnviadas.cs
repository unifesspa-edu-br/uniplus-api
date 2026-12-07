namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed record PaginasEnviadas(IReadOnlyList<PaginaDoFormulario?> PorPosicao, IReadOnlyList<RegraNaoDeclarada> NaoMontadas);
