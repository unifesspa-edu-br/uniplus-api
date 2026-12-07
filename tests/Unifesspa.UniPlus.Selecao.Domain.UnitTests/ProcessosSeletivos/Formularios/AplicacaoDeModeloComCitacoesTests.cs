namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class AplicacaoDeModeloComCitacoesTests
{
    [Theory]
    [InlineData("AUSENTE", GrafoFormularioErrorCodes.CitaDadoNaoConhecido)]
    [InlineData("INTEGRACAO", GrafoFormularioErrorCodes.CitaDadoDeIntegracao)]
    [InlineData("POSTERIOR", GrafoFormularioErrorCodes.CitaDadoPosterior)]
    public void Aplicar_ItemComCitacaoInvalida_RecusaSemCampoEIdentificaOItem(string citado, string codigo)
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        Result resultado = processo.AplicarModeloDeFormulario(Copia(Item("CAMPO", 0, citado)));
        FieldError recusa = resultado.Errors.Should().ContainSingle(e => e.Error.Code == codigo).Which;
        recusa.Field.Should().BeNull();
        recusa.Error.Message.Should().Contain("INSCRICAO").And.Contain("CAMPO");
    }

    [Fact]
    public void Aplicar_ItensEmCiclo_RecusaSemCampoEIdentificaOFormulario()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        Result resultado = processo.AplicarModeloDeFormulario(Copia(Item("A", 0, "B"), Item("B", 1, "A")));
        FieldError recusa = resultado.Errors.Should().ContainSingle(e => e.Error.Code == GrafoFormularioErrorCodes.GrafoComCiclo).Which;
        recusa.Field.Should().BeNull();
        recusa.Error.Message.Should().Contain("INSCRICAO").And.Contain("A").And.Contain("B");
    }

    [Fact]
    public void Aplicar_CitacoesIndependentes_AcumulaRecusasSemCampo()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        Result resultado = processo.AplicarModeloDeFormulario(Copia(Item("A", 0, "AUSENTE"), Item("B", 1, "INTEGRACAO")));
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            GrafoFormularioErrorCodes.CitaDadoNaoConhecido, GrafoFormularioErrorCodes.CitaDadoDeIntegracao);
        resultado.Errors.Should().OnlyContain(static erro => erro.Field == null);
    }

    [Fact]
    public void Aplicar_ItemForaDaSecaoEComCitacaoInvalida_AcumulaAsDuasRecusas()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        DadoColetado item = DadoColetadoDeTeste.Coletando("CAMPO", 0).NaSecao("AUSENTE")
            .ExibidoQuando(ExibicaoDeTeste.Quando("INTEGRACAO", Operador.Igual, true)).Construir();
        Result resultado = processo.AplicarModeloDeFormulario(Copia(item));
        resultado.Errors.Should().Contain(erro => erro.Field == "itens[0].paginaCodigo");
        resultado.Errors.Should().Contain(erro => erro.Field == null && erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoDeIntegracao);
    }

    [Fact]
    public void Aplicar_TermosComCodigoRepetidoECitacaoInvalidaDoItem_RecusaAmbos()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        CopiaDeModeloDeFormulario copia = Copia(Item("CAMPO", 0, "AUSENTE"));
        TermoDeclarado termo = TermoQueCita("POSTERIOR").Declarado;
        copia = copia with { Conteudo = copia.Conteudo with { Termos = [TermoExigidoFormulario.Proposto(termo), TermoExigidoFormulario.Proposto(termo with { Ordem = 1 })] } };
        Result resultado = processo.AplicarModeloDeFormulario(copia);
        resultado.Errors.Should().Contain(e => e.Error.Code == TermoFormularioErrorCodes.CodigoDuplicado);
        resultado.Errors.Should().Contain(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void Aplicar_OrdemRepetidaECitacaoDeFasePosterior_RecusaAmbas()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        DadoColetado a = DadoColetadoDeTeste.Coletando("A", 0).NaSecao("DADOS").Construir();
        DadoColetado b = DadoColetadoDeTeste.Coletando("B", 0).NaSecao("DADOS").Construir();
        Result resultado = processo.AplicarModeloDeFormulario(Copia(a, b, Item("CAMPO", 2, "POSTERIOR")));
        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(GrafoFormularioErrorCodes.OrdemDuplicada)
            .And.Contain(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public void Aplicar_DuasOrdensRepetidas_RecusaCadaOrdemUmaVez()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        DadoColetado[] itens = [DadoColetadoDeTeste.Coletando("A", 0).Construir(), DadoColetadoDeTeste.Coletando("B", 0).Construir(),
            DadoColetadoDeTeste.Coletando("C", 1).Construir(), DadoColetadoDeTeste.Coletando("D", 1).Construir()];
        Result resultado = processo.AplicarModeloDeFormulario(Copia(itens));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, GrafoFormularioErrorCodes.OrdemDuplicada), (null, GrafoFormularioErrorCodes.OrdemDuplicada));
    }

    private static CopiaDeModeloDeFormulario Copia(params DadoColetado[] itens) => new(
        FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao),
        new("Formulário", FormularioDeTeste.Paginas(), itens, [], []), [],
        new ModeloDeOrigem(new Guid("87ac40ca-8103-4cba-9ee0-35a497ec0a90"), "MODELO", "Modelo"))
    { CatalogoDosDados = CasosDeCitacaoDosFormularios.Catalogo() };

    private static DadoColetado Item(string codigo, int ordem, string citado) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .NaSecao("DADOS").ExibidoQuando(ExibicaoDeTeste.Quando(citado, Operador.Igual, true)).Construir();
}
