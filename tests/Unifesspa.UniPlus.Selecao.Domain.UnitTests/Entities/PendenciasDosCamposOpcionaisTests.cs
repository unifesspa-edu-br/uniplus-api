namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class PendenciasDosCamposOpcionaisTests
{
    [Fact]
    public void Publicacao_DoisCamposOpcionaisQueAlimentamRegra_RecusaAmbosEIndicaPendencia()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("RENDA_FAMILIAR"), DerivadoParaMoradores()]).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Opcional("RENDA_FAMILIAR", 0), Opcional("QUANTIDADE_DE_MORADORES", 1)]).IsSuccess.Should().BeTrue();

        FieldError[] recusas = CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Padrao)
            .Where(static recusa => recusa.Error.Code == ItemFormularioErrorCodes.OpcionalQueAlimentaRegra).ToArray();

        recusas.Select(static recusa => recusa.Field).Should().Equal("formularios", "formularios");
        recusas.Select(static recusa => recusa.Error.Message).Should().SatisfyRespectively(
            mensagem => mensagem.Should().Contain("RENDA_FAMILIAR"), mensagem => mensagem.Should().Contain("QUANTIDADE_DE_MORADORES"));
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Single(static item => item.Codigo == "formulario_campo_opcional_alimenta_regra").Ok.Should().BeFalse();
    }

    private static ConfiguracaoDerivacaoDado DerivadoParaMoradores() =>
        ConfiguracaoDerivacaoDado.Criar("OUTRO_DERIVADO", DerivadoQueDependeDe("QUANTIDADE_DE_MORADORES").Regras).Value!;
}
