namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PublicacaoDosCiclosTests
{
    [Fact]
    public void Publicacao_DoisCiclosIndependentes_DevolveAsDuasRecusas()
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        ConfiguracaoDeclarada configuracao = original.ComColeta(ApoioDaColetaComCalculos.ComCalculos(original,
            [Derivado("A", "B"), Derivado("B", "A"), Derivado("C", "D"), Derivado("D", "C")]));

        CondicoesParaRegistrarConfiguracao.Causas(configuracao, CadastrosDeTeste.Padrao)
            .Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
                ("coleta", GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo),
                ("coleta", GrafoDependenciaConjuntaErrorCodes.GrafoConjuntoComCiclo));
    }

    private static ConfiguracaoDerivacaoDado Derivado(string codigo, string citado) =>
        ConfiguracaoDerivacaoDado.Criar(codigo,
            [RegraDerivacaoConfigurada.Criar(0, "AC", [CondicaoRegraDerivacao.Criar(1, citado, Operador.Igual,
                JsonSerializer.SerializeToElement(true)).Value!]).Value!]).Value!;
}
