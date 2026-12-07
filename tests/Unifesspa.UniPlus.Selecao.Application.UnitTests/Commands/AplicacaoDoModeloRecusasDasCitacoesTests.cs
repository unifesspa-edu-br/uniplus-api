namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDoModeloRecusasDasCitacoesTests
{
    [Fact]
    public async Task Aplicar_PaginasRepetidasECitacaoDeIntegracao_RetornaAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Catalogo.Add(Declarado("EXTERNO") with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Integracao) });
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "EXTERNO", "IGUAL", true);
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Habilitacao, [item]);
        PaginaDoFormularioInput pagina = modelo.Conteudo.Paginas![0];
        modelo = modelo with { Conteudo = modelo.Conteudo with { Paginas = [pagina, pagina with { Ordem = 1 }] } };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, modelo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.paginas[1].codigo", EstruturaFormularioErrorCodes.PaginaCodigoDuplicado),
            ("modelo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente), (null, GrafoFormularioErrorCodes.CitaDadoDeIntegracao));
    }

    [Fact]
    public async Task Aplicar_ExibicaoComValorInvalidoECitacaoPosterior_RetornaAmbasUmaVez()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        DadoColetadoInput item = Item("CERTIFICADO", 0);
        CondicaoPrecondicaoInput foraDoDominio = new("MODALIDADE", "ALGUM_DE", System.Text.Json.JsonSerializer.SerializeToElement(new[] { "AC_PCD" }));
        CondicaoPrecondicaoInput posterior = new("QUILOMBOLA", "IGUAL", System.Text.Json.JsonSerializer.SerializeToElement(true));
        item = item with { Regras = item.Regras! with { Exibicao = [[foraDoDominio, posterior]] } };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item, Item("QUILOMBOLA", 1)]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.itens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            (null, GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    [Fact]
    public async Task Aplicar_GrupoRecusadoPelaForma_RetornaSomenteRecusasDaLeitura()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { Ocorrencias = null };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [], grupos: [grupo]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.grupos[0].ocorrencias.minimo", "GrupoFormulario.OcorrenciasObrigatorias"),
            ("modelo.grupos[0].ocorrencias.incluiCandidato", "GrupoFormulario.OcorrenciasObrigatorias"));
    }

    [Fact]
    public async Task Aplicar_ValorInvalidoDeDadoNaoColetado_AcumulaAsDuasRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)]);
        PaginaDoFormularioInput pagina = modelo.Conteudo.Paginas![0] with
        { Exibicao = [[new CondicaoPrecondicaoInput("QUILOMBOLA", "IGUAL", System.Text.Json.JsonSerializer.SerializeToElement("invalido"))]] };
        modelo = modelo with { Conteudo = modelo.Conteudo with { Paginas = [pagina, modelo.Conteudo.Paginas[1]] } };

        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.paginas[0].exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorIncompativelComTipo),
            (null, GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }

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
        PrepararDadosParaRecusasEmOrdem(cenario);
        DadoColetadoInput[] itens = [ItemQueCita(Item("CERTIFICADO", 0), "MODALIDADE", "ALGUM_DE", new[] { "AC_PCD" }),
            ItemQueCita(Item("QUILOMBOLA", 1), "RENDA_PER_CAPITA", "IGUAL", true),
            ItemQueCita(Item("OUTRO", 2), "RESULTADO", "IGUAL", true), ItemQueCita(Item("ULTIMO", 3), "BAIXA_RENDA", "IGUAL", true)];
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, itens));
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.itens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("modelo", AplicacaoDeModeloErrorCodes.DerivadoSemRegra),
            (null, GrafoFormularioErrorCodes.CitaDadoPosterior), (null, GrafoFormularioErrorCodes.CitaDadoNaoConhecido),
            (null, VinculoCatalogoErrorCodes.DadoDesativado));
    }

    [Fact]
    public async Task Aplicar_RecusasDeCatalogoValorCalculoFaseEOrdem_MostraSequenciaCompleta()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioComDadosCalculados();
        cenario.Processo.DefinirOpcoesDeCurso(new OpcoesDeCursoDoProcesso(1, false)).IsSuccess.Should().BeTrue();
        DadoColetadoInput[] itens = ItensComCitacoesDeCatalogoValorCalculoFaseEOrdem();
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { Ordem = 5 };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, itens, grupos: [grupo]));
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.itens[4].regras.exibicao[0][0].dado", PredicadoDnfErrorCodes.DadoDesconhecido),
            ("modelo.itens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("modelo", AplicacaoDeModeloErrorCodes.DerivadoSemRegra),
            (null, GrafoFormularioErrorCodes.CitaDadoPosterior),
            (null, GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    private static DadoColetadoInput[] ItensComCitacoesDeCatalogoValorCalculoFaseEOrdem() =>
    [
        ItemQueCita(Item("CERTIFICADO", 0), "MODALIDADE", "ALGUM_DE", new[] { "AC_PCD" }),
        ItemQueCita(Item("QUILOMBOLA", 1), "MODALIDADE_SEGUNDA_OPCAO", "ALGUM_DE", new[] { "AC" }),
        ItemQueCita(Item("OUTRO", 2), "RESULTADO", "IGUAL", true), ItemQueCita(Item("ULTIMO", 3), "RESUMO", "IGUAL", true),
        ItemQueCita(Item("NOVO", 4), "INEXISTENTE", "IGUAL", true),
    ];

    private static void PrepararDadosParaRecusasEmOrdem(CenarioDaAplicacaoDoModeloDeFormulario cenario)
    {
        cenario.FaseDoCronograma("INSCRICAO", "RESULTADO_FINAL", "HABILITACAO");
        cenario.Catalogo.Add(Declarado("RESULTADO") with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = "CLASSIFICACAO:RESULTADO", PontoResolucao = "RESULTADO_FINAL" });
        cenario.Catalogo.Add(Declarado("OUTRO"));
        cenario.Catalogo.Add(Declarado("ULTIMO"));
    }

    private static CenarioDaAplicacaoDoModeloDeFormulario CenarioComDadosCalculados()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        cenario.FaseDoCronograma("INSCRICAO", "RESULTADO_FINAL", "HABILITACAO");
        cenario.Catalogo.Add(cenario.Catalogo.Single(d => d.Codigo == "MODALIDADE") with
        { Codigo = "MODALIDADE_SEGUNDA_OPCAO", Nome = "Modalidade da segunda opção", Binding = "ATRIBUTO_CANDIDATO:MODALIDADE_SEGUNDA_OPCAO" });
        cenario.Catalogo.Add(Declarado("RESULTADO") with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = "CLASSIFICACAO:RESULTADO", PontoResolucao = "RESULTADO_FINAL" });
        cenario.Catalogo.Add(Declarado("RESUMO") with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = "RESUMO_DE_GRUPO:DECLARA_IRPF_MEMBRO_FAMILIA" });
        cenario.Catalogo.Add(Declarado("OUTRO"));
        cenario.Catalogo.Add(Declarado("ULTIMO"));
        cenario.Catalogo.Add(Declarado("NOVO"));
        return cenario;
    }
}
