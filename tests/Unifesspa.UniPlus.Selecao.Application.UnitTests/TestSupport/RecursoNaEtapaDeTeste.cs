namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class RecursoNaEtapaDeTeste
{
    private const string Resultado = "RESULTADO_PROVA";

    /// <summary>Dá à etapa o resultado preliminar e o definitivo e um recurso preenchido no formulário informado.</summary>
    internal static void Declarar(EtapaProcesso etapa, string formularioCodigo)
    {
        etapa.DefinirProdutos(
        [
            ProdutoDaEtapa.Criar(Resultado, PapelDaPublicacaoPrevista.Preliminar),
            ProdutoDaEtapa.Criar(Resultado, PapelDaPublicacaoPrevista.Definitivo),
        ]).IsSuccess.Should().BeTrue();
        etapa.DefinirRecursos([Recurso(etapa, formularioCodigo)]).IsSuccess.Should().BeTrue();
    }

    private static RecursoDaEtapa Recurso(EtapaProcesso etapa, string formularioCodigo) => RecursoDaEtapa.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('d', 64)),
        ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = formularioCodigo },
        etapa.Produtos.Single(static p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id).Value!;
}
