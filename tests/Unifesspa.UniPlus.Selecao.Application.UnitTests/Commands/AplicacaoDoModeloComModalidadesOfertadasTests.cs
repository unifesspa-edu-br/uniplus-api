namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ModalidadeNaAplicacaoDoModeloDeTeste;

public sealed class AplicacaoDoModeloComModalidadesOfertadasTests
{
    [Theory]
    [InlineData("item")]
    [InlineData("pagina")]
    [InlineData("termo")]
    public async Task Aplicar_ModalidadesOfertadas_CopiaCondicao(string posicao)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario(ofertarPessoaComDeficiencia: true);
        string[] valores = ["AC", "AC_PCD"];
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloNaPosicao(cenario, posicao, valores));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static erro => erro.Error.Message)));
        CondicaoDnf condicao = CondicaoCopiada(cenario, posicao);
        condicao.Dado.Should().Be("MODALIDADE");
        condicao.Operador.Should().Be(Operador.AlgumDe);
        condicao.Valor.EnumerateArray().Select(static valor => valor.GetString()).Should().Equal(valores);
    }

    private static CondicaoDnf CondicaoCopiada(CenarioDaAplicacaoDoModeloDeFormulario cenario, string posicao) => posicao switch
    {
        "item" => cenario.Processo.DadosColetados.Single(static item => item.DadoCodigo == "QUILOMBOLA").Regras.Exibicao!.Clausulas.Single().Condicoes.Single(),
        "pagina" => cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Paginas.Single(static pagina => pagina.Codigo == "OUTRA").Exibicao!.Clausulas.Single().Condicoes.Single(),
        "termo" => cenario.Processo.TermosExigidos.Single(static termo => termo.Codigo == "CONSULTA").Exibicao!.Clausulas.Single().Condicoes.Single(),
        _ => throw new ArgumentOutOfRangeException(nameof(posicao)),
    };
    [Fact]
    public async Task Aplicar_DocumentoComModalidadeOfertada_CopiaCondicao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario(ofertarPessoaComDeficiencia: true);
        cenario.DeclararAtendimentoEspecializado();
        DocumentoExigidoDoModeloInput documento = DocumentoDoModelo("LAUDO_MEDICO", "PCD") with
        {
            Quando = [[new CondicaoPrecondicaoInput("MODALIDADE", "IGUAL", JsonSerializer.SerializeToElement("AC_PCD"))]],
        };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloComDocumentos(documento));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static erro => erro.Error.Message)));
        cenario.Processo.DocumentosExigidos.Single().Condicoes.Should().Contain(c => c.Dado == "MODALIDADE" && c.Valor.GetString() == "AC_PCD");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Aplicar_NoveModalidades_ConfereOferta(bool ofertarPessoaComDeficiencia)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDasNoveModalidades(ofertarPessoaComDeficiencia);
        string[] valores = ["LB_PPI", "LB_Q", "LB_PCD", "LB_EP", "LI_PPI", "LI_Q", "LI_PCD", "LI_EP", "AC_PCD"];
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloNaPosicao(cenario, "termo", valores));
        if (ofertarPessoaComDeficiencia)
        {
            resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static erro => erro.Error.Message)));
            CondicaoCopiada(cenario, "termo").Valor.EnumerateArray().Select(static valor => valor.GetString()).Should().Equal(valores);
            return;
        }

        resultado.Errors.Should().ContainSingle().Which.Error.Message.Should().Contain("AC_PCD — Ampla concorrência, pessoa com deficiência");
    }

    private static CenarioDaAplicacaoDoModeloDeFormulario CenarioDasNoveModalidades(bool incluirPessoaComDeficiencia)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        string[] codigos = ["LB_PPI", "LB_Q", "LB_PCD", "LB_EP", "LI_PPI", "LI_Q", "LI_PCD", "LI_EP", "AC_PCD"];
        cenario.Ofertar([Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula),
            .. codigos.Where(codigo => incluirPessoaComDeficiencia || codigo != "AC_PCD")
                .Select(codigo => Ofertada(codigo, NaturezaLegalModalidade.AcaoAfirmativa, Quando("CERTIFICADO", true)))]);
        CadastrarModalidades(cenario);
        return cenario;
    }
}
