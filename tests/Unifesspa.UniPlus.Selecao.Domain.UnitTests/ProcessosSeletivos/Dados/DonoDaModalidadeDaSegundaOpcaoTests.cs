namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste;

public sealed class DonoDaModalidadeDaSegundaOpcaoTests
{
    [Fact]
    public void Resolver_ModalidadeDaSegundaOpcao_UsaFormularioQueColetaADependencia()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = Criar();
        ConfiguracaoDeclarada configuracao = cenario.Processo.Declaracao();
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>(), [DadoDaInscricao],
            new Dictionary<string, IReadOnlyCollection<string>> { ["MODALIDADE"] = [DadoDaInscricao] });
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(configuracao, catalogo);
        IReadOnlyList<FormulariosDonosDosDadosCalculados.DonoDoDado> donos = FormulariosDonosDosDadosCalculados.Resolver(
            configuracao, conhecimento, ["MODALIDADE", "MODALIDADE_SEGUNDA_OPCAO"]);
        donos.Single(d => d.Dado == "MODALIDADE_SEGUNDA_OPCAO").FormularioCodigo
            .Should().Be(donos.Single(d => d.Dado == "MODALIDADE").FormularioCodigo).And.Be("INSCRICAO");
    }
}
