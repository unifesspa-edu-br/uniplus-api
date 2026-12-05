namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDoModeloRecusasDasCitacoesTests
{
    [Theory]
    [InlineData("item")]
    [InlineData("pagina")]
    [InlineData("termo")]
    public async Task Aplicar_ValorNaoOfertado_OrigemIdentificaODado(string posicao)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        ModeloFormularioView modelo = ModalidadeNaAplicacaoDoModeloDeTeste.ModeloNaPosicao(cenario, posicao, ["AC_PCD"]);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);
        FieldError recusa = resultado.Errors.Should().ContainSingle().Which;
        recusa.Origem.Should().Be("MODALIDADE");
        recusa.Error.Code.Should().Be(PredicadoDnfErrorCodes.ValorForaDoDominio);
    }

    [Fact]
    public async Task Aplicar_DadoSemCalculo_NaoRecusaNovamenteSuaCitacao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "RENDA_PER_CAPITA", "IGUAL", true);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item]));
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(AplicacaoDeModeloErrorCodes.DerivadoSemRegra);
    }

    [Fact]
    public async Task Aplicar_ItemComValorNaoOfertado_NaoRecusaQuemCitaOItem()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        DadoColetadoInput rejeitado = ItemQueCita(Item("CERTIFICADO", 0), "MODALIDADE", "ALGUM_DE", new[] { "AC_PCD" });
        DadoColetadoInput citante = ItemQueCita(Item("QUILOMBOLA", 1), "CERTIFICADO", "IGUAL", true);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [rejeitado, citante]));
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PredicadoDnfErrorCodes.ValorForaDoDominio);
        resultado.Errors[0].Origem.Should().Be("MODALIDADE");
    }

    [Fact]
    public async Task Aplicar_RecusasDeDadosDiferentes_MostraTodasEmOrdem()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        cenario.FaseDoCronograma("INSCRICAO", "RESULTADO_FINAL", "HABILITACAO");
        cenario.Catalogo.Add(Declarado("RESULTADO") with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = "CLASSIFICACAO:RESULTADO", PontoResolucao = "RESULTADO_FINAL" });
        cenario.Catalogo.Add(Declarado("OUTRO"));
        cenario.Catalogo.Add(Declarado("ULTIMO"));
        DadoColetadoInput[] itens = [ItemQueCita(Item("CERTIFICADO", 0), "MODALIDADE", "ALGUM_DE", new[] { "AC_PCD" }),
            ItemQueCita(Item("QUILOMBOLA", 1), "RENDA_PER_CAPITA", "IGUAL", true),
            ItemQueCita(Item("OUTRO", 2), "RESULTADO", "IGUAL", true), ItemQueCita(Item("ULTIMO", 3), "BAIXA_RENDA", "IGUAL", true)];
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, itens));
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.itens[0].regras.exibicao", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("modelo", AplicacaoDeModeloErrorCodes.DerivadoSemRegra),
            ("modelo.itens[2]", GrafoFormularioErrorCodes.CitaDadoPosterior), ("modelo.itens", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }
}
