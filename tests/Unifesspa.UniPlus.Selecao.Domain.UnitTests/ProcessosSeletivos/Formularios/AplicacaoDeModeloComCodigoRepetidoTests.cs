namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class AplicacaoDeModeloComCodigoRepetidoTests
{
    [Fact]
    public void Aplicar_PaginasComCodigoEOrdemRepetidos_RetornaRecusasSemExcecao()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        CopiaDeModeloDeFormulario copia = Copia();
        PaginaDoFormulario pagina = copia.Conteudo.Paginas[0];
        Result resultado = processo.AplicarModeloDeFormulario(copia with { Conteudo = copia.Conteudo with { Paginas = [pagina, pagina.ComOrdem(pagina.Ordem)] } });
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (EstruturaFormularioErrorCodes.PaginaCodigoDuplicado, "paginas[1].codigo"),
            (EstruturaFormularioErrorCodes.PaginaOrdemDuplicada, "paginas[1].ordem"),
            (EstruturaFormularioErrorCodes.BlocoExigidoAusente, "paginas"));
    }

    [Fact]
    public void Aplicar_PaginaRepetidaECitacaoDeIntegracao_RetornaAmbas()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        CopiaDeModeloDeFormulario copia = Copia(Item("A", 0, "EXTERNO"));
        PaginaDoFormulario pagina = copia.Conteudo.Paginas[0];
        copia = copia with
        {
            Conteudo = copia.Conteudo with { Paginas = [pagina, pagina.ComOrdem(1)] },
            CatalogoDosDados = copia.CatalogoDosDados with { DadosDeIntegracao = ["EXTERNO"] }
        };
        Result resultado = processo.AplicarModeloDeFormulario(copia);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (EstruturaFormularioErrorCodes.PaginaCodigoDuplicado, "paginas[1].codigo"),
            (EstruturaFormularioErrorCodes.BlocoExigidoAusente, "paginas"), (EstruturaFormularioErrorCodes.ItemForaDeSecao, "itens[0].paginaCodigo"),
            (GrafoFormularioErrorCodes.CitaDadoDeIntegracao, null));
        copia.Conteudo.Itens[0].FormularioId.Should().BeNull();
    }

    [Fact]
    public void Aplicar_ItensRepetidosECitacaoIndependente_RecusaAmbos()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        Result resultado = processo.AplicarModeloDeFormulario(Copia(Item("A", 0), Item("A", 1), Item("B", 2, "AUSENTE")));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null));
    }

    [Fact]
    public void Aplicar_CitacaoNoItemRepetidoECitacaoDoDadoRepetido_OmiteAmbas()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        Result resultado = processo.AplicarModeloDeFormulario(Copia(Item("A", 0, "AUSENTE"), Item("A", 1), Item("B", 2, "A")));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null));
    }

    [Fact]
    public void Aplicar_CalculadoDependeDeCodigoRepetido_OmiteCitacao()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        CopiaDeModeloDeFormulario copia = Copia(Item("C", 0, "FAIXA_ETARIA"), Item("DATA_NASCIMENTO", 1), Item("DATA_NASCIMENTO", 2));
        copia = copia with
        {
            CatalogoDosDados = copia.CatalogoDosDados with
            {
                DependenciasDosDerivados =
            new Dictionary<string, IReadOnlyCollection<string>> { ["FAIXA_ETARIA"] = ["DATA_NASCIMENTO"] }
            }
        };
        Result resultado = processo.AplicarModeloDeFormulario(copia);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoPosterior, null));
    }

    [Fact]
    public void Aplicar_NascimentoDoMembroRepetido_OmiteCitacaoDaMaioridade()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("FAMILIA", 0).ComCampos(Campo("CAMPO", 0, "MAIOR_IDADE_MEMBRO_FAMILIA"),
            Campo("DATA_NASCIMENTO_MEMBRO_FAMILIA", 1), Campo("DATA_NASCIMENTO_MEMBRO_FAMILIA", 2)).Construir();
        CopiaDeModeloDeFormulario copia = Copia();
        copia = copia with
        {
            Conteudo = copia.Conteudo with { Grupos = [grupo] },
            CatalogoDosDados = copia.CatalogoDosDados with { DependenciasDosDerivados = DependenciasDoMembro() }
        };
        Result resultado = processo.AplicarModeloDeFormulario(copia);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoPosterior, null));
    }

    [Fact]
    public void Aplicar_MesmaInstanciaTresVezes_ApontaCodigoUmaVez()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        DadoColetado item = Item("A", 0);
        Result resultado = processo.AplicarModeloDeFormulario(Copia(item, item, item));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.OrdemDuplicada, null), (GrafoFormularioErrorCodes.DadoDuplicado, null));
    }

    [Fact]
    public void Conferir_DadoRecusadoEhDependenciaDoCalculado_OmiteCitacaoDesconhecida()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        CopiaDeModeloDeFormulario copia = Copia(Item("C", 0, "FAIXA_ETARIA"));
        copia = copia with
        {
            CatalogoDosDados = copia.CatalogoDosDados with
            {
                DependenciasDosDerivados =
            new Dictionary<string, IReadOnlyCollection<string>> { ["FAIXA_ETARIA"] = ["DATA_NASCIMENTO"] }
            }
        };
        RecusasDaCopiaDoModelo recusas = ConferirCitacoes(processo.Declaracao(), copia, new HashSet<string> { "DATA_NASCIMENTO" });
        recusas.Citacoes.Should().BeEmpty();
    }

    [Fact]
    public void Conferir_DadoRecusadoCitadoAntesDeSuaOrdem_MantemRecusaDeOrdem()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        CopiaDeModeloDeFormulario copia = Copia(Item("C", 0, "X"), Item("X", 1));

        RecusasDaCopiaDoModelo recusas = ConferirCitacoes(processo.Declaracao(), copia, new HashSet<string> { "X" });

        recusas.Citacoes.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.CitaDadoPosterior, null));
    }

    [Fact]
    public void Aplicar_GruposRepetidos_NaoJulgaCamposDoSegundo()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        GrupoColetado primeiro = GrupoColetadoDeTeste.Agrupando("GRUPO", 0).ComCampos(Campo("PRIMEIRO", 0)).Construir();
        GrupoColetado segundo = GrupoColetadoDeTeste.Agrupando("GRUPO", 1)
            .ComCampos(Campo("ANTERIOR", 0), Campo("CAMPO", 1, "ANTERIOR"), Campo("OUTRO", 2, "AUSENTE")).Construir();
        CopiaDeModeloDeFormulario copia = Copia();
        Result resultado = processo.AplicarModeloDeFormulario(copia with { Conteudo = copia.Conteudo with { Grupos = [primeiro, segundo] } });
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null));
    }

    [Fact]
    public void Aplicar_ItemECampoComMesmoCodigo_JulgaOutroCampo()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("GRUPO", 1).ComCampos(Campo("A", 0), Campo("CAMPO", 1, "AUSENTE")).Construir();
        CopiaDeModeloDeFormulario copia = Copia(Item("A", 0));
        Result resultado = processo.AplicarModeloDeFormulario(copia with { Conteudo = copia.Conteudo with { Grupos = [grupo] } });
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null));
    }

    [Fact]
    public void Aplicar_GrupoComCodigoDeCalculo_OmiteCitacaoDoCalculoEJulgaOutra()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("RENDA", [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;
        processo.DefinirRegrasDerivacao([calculo]).IsSuccess.Should().BeTrue();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("RENDA", 2).ComCampos(Campo("MEMBRO", 0)).Construir();
        CopiaDeModeloDeFormulario copia = Copia(Item("A", 0, "RENDA"), Item("B", 1, "AUSENTE"));
        copia = copia with { Conteudo = copia.Conteudo with { Grupos = [grupo] }, CatalogoDosDados = copia.CatalogoDosDados with { DadosDeIntegracao = ["RENDA"] } };
        Result resultado = processo.AplicarModeloDeFormulario(copia);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado, "grupos"), (GrafoFormularioErrorCodes.CitaDadoDeIntegracao, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null));
    }

    [Fact]
    public void Aplicar_PaginaETermoComCodigoRepetido_RecusaCitacoesAoDadoRemovido()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        processo.DefinirDadosColetados(FormularioDeTeste.FormularioDaInscricao, [Item("REMOVIDO", 0)], CasosDeCitacaoDosFormularios.Catalogo()).IsSuccess.Should().BeTrue();
        CopiaDeModeloDeFormulario copia = Copia(Item("RENDA", 0), Item("RENDA", 1));
        TermoExigidoFormulario termo = TermoExigidoFormulario.Proposto(TermoQueCita("REMOVIDO").Declarado with { Codigo = "RENDA" });
        copia = copia with { Conteudo = copia.Conteudo with { Paginas = PaginasComExibicao("REMOVIDO"), Termos = [termo] } };
        Result resultado = processo.AplicarModeloDeFormulario(copia);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null));
    }

    [Fact]
    public void Aplicar_DoisCodigosDoGrupoUsadosEmOutroFormulario_ApontaAmbos()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [Item("A", 0), Item("B", 1)], CasosDeCitacaoDosFormularios.Catalogo()).IsSuccess.Should().BeTrue();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("A", 0).ComCampos(DadoColetadoDeTeste.Coletando("B", 0).Construir()).Construir();
        CopiaDeModeloDeFormulario copia = Copia() with { Conteudo = Copia().Conteudo with { Grupos = [grupo] } };
        Result resultado = processo.AplicarModeloDeFormulario(copia);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field, e.Origem)).Should().Equal(
            (DadoColetadoErrorCodes.DadoDuplicado, "grupos[0].codigo", "A"), (DadoColetadoErrorCodes.DadoDuplicado, "grupos[0].subitens[0].dadoCodigo", "B"));
    }

    private static RecusasDaCopiaDoModelo ConferirCitacoes(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, IReadOnlySet<string> recusados) =>
        ConferenciaDasCitacoesDaCopiaDoModelo.Conferir(configuracao, copia,
            ColetaEnviada.DosAceitos(copia.Conteudo.Itens, copia.Conteudo.Grupos, PosicoesEnviadas.Nenhuma), recusados, [.. copia.Conteudo.Paginas.Select(PaginaEnviada.Montada)]);

    private static Dictionary<string, IReadOnlyCollection<string>> DependenciasDoMembro() => new()
    {
        ["MAIOR_IDADE_MEMBRO_FAMILIA"] = ["IDADE_MEMBRO_FAMILIA"],
        ["IDADE_MEMBRO_FAMILIA"] = ["DATA_NASCIMENTO_MEMBRO_FAMILIA"],
    };

    [Fact]
    public void Aplicar_DoisGruposComCodigoDeOutroFormulario_ApontaCadaGrupo()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [Item("A", 0)], CasosDeCitacaoDosFormularios.Catalogo()).IsSuccess.Should().BeTrue();
        GrupoColetado primeiro = GrupoColetadoDeTeste.Agrupando("G1", 0).ComCampos(Campo("A", 0)).Construir();
        GrupoColetado segundo = GrupoColetadoDeTeste.Agrupando("G2", 1).ComCampos(Campo("A", 0)).Construir();
        CopiaDeModeloDeFormulario copia = Copia();
        Result resultado = processo.AplicarModeloDeFormulario(copia with { Conteudo = copia.Conteudo with { Grupos = [primeiro, segundo] } });
        resultado.Errors.Select(static e => (e.Error.Code, e.Field, e.Origem)).Should().Equal(
            (DadoColetadoErrorCodes.DadoDuplicado, "grupos[0].subitens[0].dadoCodigo", "A"), (DadoColetadoErrorCodes.DadoDuplicado, "grupos[1].subitens[0].dadoCodigo", "A"),
            (GrafoFormularioErrorCodes.DadoDuplicado, null, "A"));
    }

    [Fact]
    public void Aplicar_DerivacaoComCodigoDeGrupoDeOutroFormulario_ApontaDerivacoes()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("FAMILIA", 0).ComCampos(Campo("MEMBRO", 0)).Construir();
        processo.DefinirItens([], papel: PapelDoFormularioDeTeste.Habilitacao, grupos: [grupo]).IsSuccess.Should().BeTrue();
        ConfiguracaoDerivacaoDado derivacao = ConfiguracaoDerivacaoDado.Criar("FAMILIA", [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;
        Result resultado = processo.AplicarModeloDeFormulario(Copia() with { DerivacoesNovas = [derivacao] });
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((DadoColetadoErrorCodes.DadoDuplicado, "derivacoes"));
    }

    private static CopiaDeModeloDeFormulario Copia(params DadoColetado[] itens) => new(
        FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao),
        new("Formulário", FormularioDeTeste.Paginas(), itens, [], []), [],
        new ModeloDeOrigem(new Guid("87ac40ca-8103-4cba-9ee0-35a497ec0a90"), "MODELO", "Modelo"))
    { CatalogoDosDados = CasosDeCitacaoDosFormularios.Catalogo() };

    private static DadoColetado Campo(string codigo, int ordem, string? citado = null)
    {
        DadoColetadoDeTeste campo = DadoColetadoDeTeste.Coletando(codigo, ordem);
        return citado is null ? campo.Construir() : campo.ExibidoQuando(ExibicaoDeTeste.Quando(citado, Operador.Igual, true)).Construir();
    }

    private static DadoColetado Item(string codigo, int ordem, string? citado = null)
    {
        DadoColetadoDeTeste item = DadoColetadoDeTeste.Coletando(codigo, ordem).NaSecao("DADOS");
        return citado is null ? item.Construir() : item.ExibidoQuando(ExibicaoDeTeste.Quando(citado, Operador.Igual, true)).Construir();
    }
}
