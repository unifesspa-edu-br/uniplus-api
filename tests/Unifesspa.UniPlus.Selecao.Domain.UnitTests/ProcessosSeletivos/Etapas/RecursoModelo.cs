namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As janelas recursais que os testes das etapas declaram.</summary>
internal static class RecursoModelo
{
    /// <summary>O recurso cujo prazo corre da divulgação do resultado preliminar dado.</summary>
    internal static RecursoDaEtapa AoAto(Guid produtoAncoraId, decimal horas = 48m) => RecursoDaEtapa.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados(horas, UnidadePrazo.Horas),
        produtoAncoraId).Value!;
}
