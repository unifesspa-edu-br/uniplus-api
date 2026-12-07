namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ValueObjects;

/// <summary>
/// Tudo o que a aplicação do modelo calculou antes de mudar o processo: a cópia que o agregado confere, a
/// posição de cada parte no modelo e o relatório.
/// </summary>
internal sealed record PlanoDaAplicacaoDoModelo(
    CopiaDeModeloDeFormulario Copia,
    IndicesNoModelo Indices,
    RelatorioDaAplicacaoDoModelo Relatorio);
