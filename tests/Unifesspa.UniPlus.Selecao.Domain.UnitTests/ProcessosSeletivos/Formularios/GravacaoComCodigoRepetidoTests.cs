namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class GravacaoComCodigoRepetidoTests
{
    [Theory]
    [InlineData("AUSENTE", GrafoFormularioErrorCodes.CitaDadoNaoConhecido)]
    [InlineData("POSTERIOR", GrafoFormularioErrorCodes.CitaDadoPosterior)]
    public void DefinirDadosColetados_CodigoRepetidoECitacaoIndependente_RecusaAmbos(string citado, string codigo)
    {
        Result resultado = Gravar([Item("A", 0), Item("A", 1), Item("C", 2, citado)]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null), (codigo, "itens[2].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_DoisCodigosRepetidos_ApontaAmbos()
    {
        Result resultado = Gravar([Item("A", 0), Item("A", 1), Item("B", 2), Item("B", 3)]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field, e.Origem)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null, "A"), (GrafoFormularioErrorCodes.DadoDuplicado, null, "B"));
    }

    [Fact]
    public void DefinirDadosColetados_RecusasIndependentes_AcumulaNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("FAMILIA", 1).ComCampos(Item("MEMBRO", 0)).Construir();
        processo.DefinirItens([Item("RENDA", 0)], grupos: [grupo]).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        DadoColetado foraDaSecao = DadoColetadoDeTeste.Coletando("A", 0).NaSecao("AUSENTE").Construir();
        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [foraDaSecao, Item("A", 1), Item("FAMILIA", 2), Item("RENDA", 2), Item("C", 4, "AUSENTE")], CasosDeCitacaoDosFormularios.Catalogo());
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.OrdemDuplicada, null), (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[4].regras.exibicao[0][0].dado"),
            (DadoColetadoErrorCodes.DadoDuplicado, "itens[2].dadoCodigo"), (DadoColetadoErrorCodes.DadoDuplicado, "itens[3].dadoCodigo"),
            (EstruturaFormularioErrorCodes.ItemForaDeSecao, "itens[0].paginaCodigo"));
    }

    [Fact]
    public void DefinirDadosColetados_CitacoesDoCodigoRepetidoOuNoItemRepetido_OmiteCitacoes()
    {
        Result resultado = Gravar([Item("C", 0, "A"), Item("A", 1, "AUSENTE"), Item("A", 2)]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoPosterior, "itens[0].regras.exibicao[0][0].dado"),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[1].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_CalculadoDependeDeCodigoRepetido_OmiteCitacao()
    {
        CatalogoDosDadosCitados catalogo = CasosDeCitacaoDosFormularios.Catalogo() with
        { DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>> { ["FAIXA_ETARIA"] = ["DATA_NASCIMENTO"] } };
        DadoColetado[] itens = [Item("C", 0, "FAIXA_ETARIA"), Item("DATA_NASCIMENTO", 1), Item("DATA_NASCIMENTO", 2)];
        Result resultado = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo.DefinirDadosColetados(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), itens, catalogo);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoPosterior, "itens[0].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_NascimentoDoMembroRepetido_OmiteCitacaoDaMaioridade()
    {
        CatalogoDosDadosCitados catalogo = CasosDeCitacaoDosFormularios.Catalogo() with
        {
            DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>>
            { ["MAIOR_IDADE_MEMBRO_FAMILIA"] = ["IDADE_MEMBRO_FAMILIA"], ["IDADE_MEMBRO_FAMILIA"] = ["DATA_NASCIMENTO_MEMBRO_FAMILIA"] }
        };
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("FAMILIA", 0).ComCampos(
            Item("CAMPO", 0, "MAIOR_IDADE_MEMBRO_FAMILIA"), Item("DATA_NASCIMENTO_MEMBRO_FAMILIA", 1), Item("DATA_NASCIMENTO_MEMBRO_FAMILIA", 2)).Construir();
        Result resultado = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo.DefinirDadosColetados(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), [], catalogo, [grupo]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoPosterior, "grupos[0].subitens[0].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_MesmaInstanciaRepetida_ApontaCodigoUmaVez()
    {
        DadoColetado item = Item("A", 0);
        Result resultado = Gravar([item, item, item]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.OrdemDuplicada, null), (GrafoFormularioErrorCodes.DadoDuplicado, null));
    }

    [Fact]
    public void DefinirDadosColetados_CodigoRepetidoECiclo_RecusaAmbos()
    {
        Result resultado = Gravar([Item("A", 0, "B"), Item("A", 1), Item("B", 2, "A")]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoPosterior, "itens[0].regras.exibicao[0][0].dado"),
            (GrafoFormularioErrorCodes.GrafoComCiclo, null));
    }

    [Fact]
    public void DefinirDadosColetados_GruposRepetidos_NaoJulgaCampoDoSegundoGrupo()
    {
        GrupoColetado primeiro = GrupoColetadoDeTeste.Agrupando("GRUPO", 0).ComCampos(Item("PRIMEIRO", 0)).Construir();
        GrupoColetado segundo = GrupoColetadoDeTeste.Agrupando("GRUPO", 1)
            .ComCampos(Item("ANTERIOR", 0), Item("CAMPO", 1, "ANTERIOR"), Item("OUTRO", 2, "AUSENTE")).Construir();
        Result resultado = Gravar([], [primeiro, segundo]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "grupos[1].subitens[2].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_ItemECampoComMesmoCodigo_JulgaOutrosCampos()
    {
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("GRUPO", 1).ComCampos(Item("A", 0), Item("CAMPO", 1, "AUSENTE")).Construir();
        Result resultado = Gravar([Item("A", 0)], [grupo]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "grupos[0].subitens[1].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_GrupoComCodigoDeCalculo_RecusaColisaoECitacaoIndependente()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("RENDA", [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;
        processo.DefinirRegrasDerivacao([calculo]).IsSuccess.Should().BeTrue();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("RENDA", 2).ComCampos(Item("MEMBRO", 0)).Construir();
        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao),
            [Item("A", 0, "RENDA"), Item("B", 1, "AUSENTE")], CasosDeCitacaoDosFormularios.Catalogo() with { DadosDeIntegracao = ["RENDA"] }, [grupo]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado, "grupos"),
            (GrafoFormularioErrorCodes.CitaDadoDeIntegracao, "itens[0].regras.exibicao[0][0].dado"),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[1].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_CodigoRepetidoEColisao_RecusaAmbos()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("RENDA", [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;
        processo.DefinirRegrasDerivacao([calculo]).IsSuccess.Should().BeTrue();
        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao),
            [Item("RENDA", 0), Item("RENDA", 1)], CasosDeCitacaoDosFormularios.Catalogo());
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado, "itens"),
            (GrafoFormularioErrorCodes.DadoDuplicado, null));
    }

    [Fact]
    public void PlanejarItens_PaginaETermoComCodigoRepetido_RecusaCitacoesAoDadoRemovido()
    {
        FormularioProcesso origem = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso destino = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao, PaginasComExibicao("REMOVIDO"));
        TermoExigidoFormulario termo = TermoExigidoFormulario.Proposto(TermoQueCita("REMOVIDO").Declarado with { Codigo = "RENDA" }).Em(destino);
        ConfiguracaoDeclarada configuracao = ApoioDaConferenciaDosFormularios.Configuracao([origem, destino], [Item("REMOVIDO", 0).Em(origem)], [termo]);
        Result<MudancaDaConfiguracao> resultado = RegrasDaColeta.Planejar(configuracao, origem.Codigo,
            [Item("RENDA", 0), Item("RENDA", 1)], [], CatalogoDosDadosCitados.Vazio, ApoioDaConferenciaDosFormularios.Posicoes("RENDA", "RENDA"));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null));
    }

    [Fact]
    public void DefinirDadosColetados_RepetidoPosterior_RecusaCitacao()
    {
        Result resultado = Gravar([Item("C", 0, "A"), Item("A", 1), Item("A", 2)]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoPosterior, "itens[0].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_CitacaoNoSegundoRepetido_ApontaSegundaOcorrencia()
    {
        Result resultado = Gravar([Item("A", 0), Item("A", 1, "AUSENTE")]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[1].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_GruposRepetidos_CampoCitaIrmaoDoSegundoGrupo()
    {
        GrupoColetado primeiro = GrupoColetadoDeTeste.Agrupando("GRUPO", 0).ComCampos(Item("PRIMEIRO", 0)).Construir();
        GrupoColetado segundo = GrupoColetadoDeTeste.Agrupando("GRUPO", 1).ComCampos(Item("ANTERIOR", 0), Item("CAMPO", 1, "ANTERIOR")).Construir();
        Result resultado = Gravar([], [primeiro, segundo]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null));
    }

    [Fact]
    public void DefinirDadosColetados_RepetidoComUmaOcorrenciaAnterior_NaoRecusaCitacao()
    {
        Result resultado = Gravar([Item("A", 9), Item("C", 5, "A"), Item("A", 1)]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null));
    }

    [Fact]
    public void DefinirDadosColetados_RepetidosComOrdemInvertida_ApontaCadaCitacao()
    {
        Result resultado = Gravar([Item("A", 9, "AUSENTE"), Item("A", 1, "DESCONHECIDO")]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[1].regras.exibicao[0][0].dado"),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[0].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_RepetidosComMesmaOrdem_ApontaCadaCitacao()
    {
        Result resultado = Gravar([Item("A", 1, "AUSENTE"), Item("A", 1, "DESCONHECIDO")]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.OrdemDuplicada, null), (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[0].regras.exibicao[0][0].dado"),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[1].regras.exibicao[0][0].dado"));
    }

    [Fact]
    public void DefinirDadosColetados_InformadoCitaIndiretamenteRepetido_ConfereCadaCitacao()
    {
        Result resultado = Gravar([Item("A", 0, "X"), Item("C", 1, "A"), Item("X", 2), Item("X", 3)]);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoPosterior, "itens[0].regras.exibicao[0][0].dado"));
    }

    private static Result Gravar(IReadOnlyList<DadoColetado> itens) =>
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo.DefinirDadosColetados(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), itens, CasosDeCitacaoDosFormularios.Catalogo());

    private static Result Gravar(IReadOnlyList<DadoColetado> itens, IReadOnlyList<GrupoColetado> grupos) =>
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo.DefinirDadosColetados(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), itens, CasosDeCitacaoDosFormularios.Catalogo(), grupos);

    private static DadoColetado Item(string codigo, int ordem, string? citado = null)
    {
        DadoColetadoDeTeste construtor = DadoColetadoDeTeste.Coletando(codigo, ordem);
        if (citado is not null) construtor = construtor.ExibidoQuando(ExibicaoDeTeste.Quando(citado, Operador.Igual, true));
        return construtor.Construir();
    }
}
