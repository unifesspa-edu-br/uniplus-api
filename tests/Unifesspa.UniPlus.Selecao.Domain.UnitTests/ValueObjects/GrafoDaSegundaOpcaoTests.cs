namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class GrafoDaSegundaOpcaoTests
{
    private const string Segunda = "MODALIDADE_SEGUNDA_OPCAO";
    private static readonly FormularioProcesso Formulario = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);

    [Fact]
    public void Construir_CampoDaModalidadeDependeDaSegundaOpcao_RecusaCiclo()
    {
        DadoColetado campo = Campo("PCD", Segunda);
        Result<GrafoDependenciaConjunta> resultado = Construir([campo], [Modalidade("PCD")]);
        resultado.Error!.Code.Should().Be(GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo);
    }

    [Fact]
    public void Construir_ModalidadeDependeDaSegundaOpcao_RecusaCiclo()
    {
        Result<GrafoDependenciaConjunta> resultado = Construir([], [Modalidade(Segunda)]);
        resultado.Error!.Code.Should().Be(GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo);
    }

    [Fact]
    public void Construir_SemCitacaoDaSegundaOpcao_NaoIncluiDado()
    {
        GrafoDependenciaConjunta grafo = Construir([Campo("PCD")], [Modalidade("PCD")]).Value!;
        grafo.Partes.Select(static parte => parte.Codigo).Should().NotContain(Segunda);
    }

    private static DadoColetado Campo(string codigo, params string[] citados) =>
        DadoColetadoDeTeste.Coletando(codigo, 0)
            .ExibidoQuando(ExibicaoDeTeste.QuandoTodas([.. citados.Select(static c => (c, Operador.Igual, (object)true))]))
            .Construir().Em(Formulario);

    private static ConfiguracaoDerivacaoDado Modalidade(string citado) => ConfiguracaoDerivacaoDado.Criar("MODALIDADE",
        [RegraDerivacaoConfigurada.Criar(0, "AC", [CondicaoRegraDerivacao.Criar(1, citado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!]).Value!;

    private static Result<GrafoDependenciaConjunta> Construir(DadoColetado[] campos, ConfiguracaoDerivacaoDado[] regras) =>
        GrafoDependenciaConjunta.Construir(campos, regras, [], [Formulario], []);
}
