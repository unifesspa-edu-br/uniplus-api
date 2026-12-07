namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class GravacaoDeTermosComCodigoRepetidoTests
{
    [Fact]
    public void Gravar_DoisParesRepetidosECitacaoIndependente_AcumulaRecusas()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        TermoExigidoFormulario[] termos = [Termo("A", 0), Termo("A", 1), Termo("B", 2), Termo("B", 3), Termo("C", 4, "AUSENTE")];
        Result resultado = processo.DefinirTermosDoFormulario(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), termos, CatalogoDosDadosCitados.Vazio);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (TermoFormularioErrorCodes.CodigoDuplicado, "termos[1].codigo"),
            (TermoFormularioErrorCodes.CodigoDuplicado, "termos[3].codigo"),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "termos[4].regras.exibicao[0][0].dado"));
    }

    private static TermoExigidoFormulario Termo(string codigo, int ordem, string? citado = null) =>
        TermoExigidoFormulario.Proposto(TermoQueCita(citado ?? "AUSENTE", ordem).Declarado with { Codigo = codigo, Exibicao = citado is null ? null : TermoQueCita(citado, ordem).Declarado.Exibicao });
}
