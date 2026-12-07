namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OrdemDasRecusasNaGravacaoDeItensTests
{
    [Fact]
    public void DefinirDadosColetados_RecusasIndependentes_SaemNaOrdemDasRegras()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("FAMILIA", 1).ComCampos(Item("MEMBRO", 0)).Construir();
        processo.DefinirItens([Item("RENDA", 0)], grupos: [grupo]).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        DadoColetado item = ItemComImpedimento();
        CatalogoDosDadosCitados catalogo = FormularioDeTeste.CatalogoDeTeste with { DadosDeIntegracao = ["INTEGRACAO"] };

        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [item, Item("FAMILIA", 1), Item("RENDA", 2)], catalogo);

        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(ItemFormularioErrorCodes.ImpedimentoForaDaInscricao,
            GrafoFormularioErrorCodes.CitaDadoDeIntegracao, DadoColetadoErrorCodes.DadoDuplicado,
            DadoColetadoErrorCodes.DadoDuplicado, EstruturaFormularioErrorCodes.ItemForaDeSecao);
    }

    [Fact]
    public void DefinirDadosColetados_OrdemRepetidaECitacaoDeFasePosterior_RecusaAmbas()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao),
            [Item("A", 0), Item("B", 0), ItemQueCitaPosterior()], CasosDeCitacaoDosFormularios.Catalogo());
        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(GrafoFormularioErrorCodes.OrdemDuplicada)
            .And.Contain(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public void DefinirDadosColetados_OrdemECodigoRepetidos_RecusaTambemCitacaoIndependente()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao),
            [Item("A", 0), Item("B", 0), Item("A", 2), ItemQueCitaPosterior()], CasosDeCitacaoDosFormularios.Catalogo());
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.OrdemDuplicada, null),
            (GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoPosterior, "itens[3].regras.exibicao[0][0].dado"));
    }

    private static DadoColetado ItemQueCitaPosterior() => DadoColetadoDeTeste.Coletando("CAMPO", 3)
        .ExibidoQuando(ExibicaoDeTeste.Quando("POSTERIOR", Operador.Igual, true)).Construir();

    private static DadoColetado ItemComImpedimento() => DadoColetadoDeTeste.Coletando("A", 0).NaSecao("AUSENTE")
        .ComImpedimento(new Impedimento(ExibicaoDeTeste.Quando("A", Operador.Igual, true), "Não pode prosseguir."))
        .ExibidoQuando(ExibicaoDeTeste.Quando("INTEGRACAO", Operador.Igual, true)).Construir();

    private static DadoColetado Item(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem).Construir();
}
