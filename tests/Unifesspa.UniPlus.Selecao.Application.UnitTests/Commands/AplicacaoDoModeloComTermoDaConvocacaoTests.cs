namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDoModeloComTermoDaConvocacaoTests
{
    [Fact]
    public async Task Aplicar_HabilitacaoDepoisDoResultado_CopiaTermoDaConvocacao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, ModeloComTermo(cenario, PapelDoFormularioDeTeste.Habilitacao));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => e.Error.Message)));
        cenario.Processo.TermosExigidos.Single().Exibicao!.Clausulas.Single().Condicoes.Single().Dado.Should().Be("MODALIDADE_CONVOCACAO");
    }

    [Fact]
    public async Task Aplicar_InscricaoAntesDoResultado_RecusaTermoDaConvocacao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloComTermo(cenario, PapelDoFormularioDeTeste.Inscricao));
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
        cenario.Processo.TermosExigidos.Should().BeEmpty();
    }

    private static CenarioDaAplicacaoDoModeloDeFormulario Cenario()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        cenario.FaseDoCronograma("INSCRICAO", "RESULTADO_FINAL", "HABILITACAO");
        cenario.Catalogo.Add(cenario.Catalogo.Single(d => d.Codigo == "MODALIDADE") with
        { Codigo = "MODALIDADE_CONVOCACAO", Nome = "Modalidade da convocação", Binding = "CLASSIFICACAO:MODALIDADE_CONVOCACAO", PontoResolucao = "RESULTADO_FINAL" });
        return cenario;
    }

    private static ModeloFormularioView ModeloComTermo(CenarioDaAplicacaoDoModeloDeFormulario cenario, PapelDoFormularioDeTeste papel)
    {
        Guid termo = Guid.NewGuid();
        Guid versao = Guid.NewGuid();
        cenario.Termos.ListarVersoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(
            [new VersaoTermoConsentimentoView(termo, versao, "CONSULTA", 1, new ConteudoDaVersaoDoTermo("Consulta", "Autorizo.", "Base legal", new string('b', 64)))]);
        CondicaoPrecondicaoInput condicao = new("MODALIDADE_CONVOCACAO", "IGUAL", JsonSerializer.SerializeToElement("AC"));
        TermoExigidoInput entrada = EntradaDoTermoExigidoDeTeste.Exigindo("CONSULTA").DaVersao(termo, versao).ExibidoQuando([[condicao]]).Construir();
        return Modelo(papel, [Item("CERTIFICADO", 0)], termos: [entrada]);
    }
}
