namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ApoioDaAvaliacaoDosDocumentos;

public sealed class DependenciasDaModalidadeDaSegundaOpcaoTests
{
    [Fact]
    public void Dependencias_DocumentoCitaSegundaOpcao_IncluemCampoDaModalidade()
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(Condicional(FaseDaInscricao, ("MODALIDADE_SEGUNDA_OPCAO", true)));
        PredicadoDnf quando = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(BaixaRenda, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        DerivacaoDoDado modalidade = DerivacaoDoDado.CriarBooleana("MODALIDADE", [RegraDerivacao.CriarBooleana(quando)], [BaixaRenda]).Value!;
        DefinicaoFormulario definicao = new(configuracao.Definicao.Paginas, [], [modalidade]);
        AvaliacaoDaInscricao.Dependencias(configuracao with { Definicao = definicao }).Dados.Should().Contain(BaixaRenda);
    }
}
