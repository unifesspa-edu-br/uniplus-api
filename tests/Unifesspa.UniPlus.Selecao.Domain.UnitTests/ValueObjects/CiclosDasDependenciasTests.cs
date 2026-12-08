namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CiclosDasDependenciasTests
{
    [Fact]
    public void Construir_DoisCiclosIndependentes_DevolveAmbos()
    {
        Result<GrafoDependenciaConjunta> resultado = GrafoDependenciaConjunta.Construir([], [DerivadoDe("D", "C"), DerivadoDe("B", "A"),
            DerivadoDe("C", "D"), DerivadoDe("A", "B")], [], [], []);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo),
            (null, GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo));
        resultado.Errors.Select(static e => e.Error.Message).Should().Equal(
            "As dependências entre campos, dados, exigências, seções e termos da configuração formam um ciclo: Dado do candidato A → Dado do candidato B → Dado do candidato A.",
            "As dependências entre campos, dados, exigências, seções e termos da configuração formam um ciclo: Dado do candidato C → Dado do candidato D → Dado do candidato C.");
    }

    [Fact]
    public void Construir_CiclosComParteEmComum_DevolveUmaRecusa()
    {
        Result<GrafoDependenciaConjunta> resultado = GrafoDependenciaConjunta.Construir([], [DerivadoDe("A", "B", "C"),
            DerivadoDe("B", "A"), DerivadoDe("C", "A")], [], [], []);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo));
    }

    [Fact]
    public void Construir_CitacaoIndiretaPorDadoDoSistema_RecusaCiclo()
    {
        FormularioProcesso formulario = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);
        DadoColetado campo = DadoColetadoDeTeste.Coletando("PCD", 0)
            .ExibidoQuando(ExibicaoDeTeste.QuandoTodas([("MODALIDADE_SEGUNDA_OPCAO", Operador.Igual, (object)true)]))
            .Construir().Em(formulario);
        Result<GrafoDependenciaConjunta> resultado = GrafoDependenciaConjunta.Construir(
            [campo], [DerivadoDe("MODALIDADE", "PCD")], [], [formulario], []);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo));
        resultado.Error!.Message.Should().Contain("MODALIDADE_SEGUNDA_OPCAO").And.Contain("MODALIDADE").And.Contain("PCD");
    }

    private static ConfiguracaoDerivacaoDado DerivadoDe(string codigo, params string[] citados) =>
        ConfiguracaoDerivacaoDado.Criar(codigo,
        [
            RegraDerivacaoConfigurada.Criar(0, "AC",
                [.. citados.Select(static c => CondicaoRegraDerivacao.Criar(
                    1, c, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!,
        ]).Value!;
}
