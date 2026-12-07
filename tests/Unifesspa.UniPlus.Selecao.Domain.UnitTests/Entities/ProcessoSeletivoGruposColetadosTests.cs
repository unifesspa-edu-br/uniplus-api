namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os grupos repetíveis do formulário no processo (UNI-REQ-0146): o grupo é dono dos seus campos,
/// que são dados de membro — nunca itens, nunca citados fora do grupo — e entra nas mesmas
/// conferências dos itens: grafo, teto, produtor único, seções e remoção.
/// </summary>
public sealed class ProcessoSeletivoGruposColetadosTests
{
    private static readonly ModeloDeOrigem OrigemDoModelo = new(Guid.CreateVersion7(), "MODELO", "Modelo fictício");

    [Fact]
    public void DefinirDadosColetados_ComGrupo_GuardaOGrupoComOsCamposForaDosItens()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens([Item("RENDA", 0)], grupos: [Grupo("COMPOSICAO", 1, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.DadosColetados.ForaDoConjuntoBasico().Select(static f => f.DadoCodigo).Should().Equal("RENDA");
        GrupoColetado grupo = processo.GruposColetados.Should().ContainSingle().Subject;
        grupo.ProcessoSeletivoId.Should().Be(processo.Id);
        grupo.Subitens.Should().ContainSingle().Which.FormularioId.Should().Be(processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Id);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void DefinirDadosColetados_GruposOmitidosFicam_ListaVaziaRemove(bool listaVazia, int esperados)
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Item("RENDA", 0)], grupos: [Grupo("COMPOSICAO", 1, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]).IsSuccess.Should().BeTrue();

        processo.DefinirItens([Item("RENDA", 0)], grupos: listaVazia ? [] : null).IsSuccess.Should().BeTrue();

        processo.GruposColetados.Should().HaveCount(esperados);
        processo.Campos.ForaDoConjuntoBasico().Should().HaveCount(1 + esperados);
    }

    [Fact]
    public void DefinirDadosColetados_ItemQueCitaCampoDoGrupo_Recusa()
    {
        Result resultado = NovoProcesso().DefinirItens(
            [Item("RENDA", 2, citado: "PARENTESCO_MEMBRO_FAMILIA")], grupos: [Grupo("COMPOSICAO", 1, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
    }

    [Fact]
    public void DefinirDadosColetados_GrupoECamposContamNoTeto()
    {
        DadoColetado[] itens = [.. Enumerable.Range(0, FormaDoItem.MaximoDeItens - 1).Select(static i => Item($"ITEM_{i}", i))];

        Result resultado = NovoProcesso().DefinirItens(itens, grupos: [Grupo("COMPOSICAO", FormaDoItem.MaximoDeItens, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ItemFormularioErrorCodes.ItensEmExcesso);
    }

    [Fact]
    public void DefinirDadosColetados_CampoDeGrupoJaProduzidoEmOutroFormulario_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([], grupos: [Grupo("COMPOSICAO", 0, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]).IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirItens(
            [], papel: PapelDoFormularioDeTeste.Habilitacao, grupos: [Grupo("FAMILIA", 0, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        resultado.Error!.Code.Should().Be(DadoColetadoErrorCodes.DadoDuplicado);
    }

    [Theory]
    [InlineData("COMPOSICAO", null)]
    [InlineData("RENDA", null)]
    [InlineData("FAMILIA", "COMPOSICAO")]
    public void DefinirDadosColetados_CodigoDeGrupoRepetidoNoProcesso_Recusa(string codigoDoGrupo, string? item)
    {
        // Habilitação e isenção não conhecem os dados uma da outra: a recusa é a do processo, não a do grafo.
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens(
            [Item("RENDA", 0)], papel: PapelDoFormularioDeTeste.Habilitacao, grupos: [Grupo("COMPOSICAO", 1, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))])
            .IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirItens(
            item is null ? [] : [Item(item, 0)],
            papel: PapelDoFormularioDeTeste.IsencaoTaxa,
            grupos: [Grupo(codigoDoGrupo, 1, Campo("OUTRO_CAMPO", 0))]);

        resultado.Error!.Code.Should().Be(DadoColetadoErrorCodes.DadoDuplicado);
    }

    [Fact]
    public void DefinirDadosColetados_CodigoRepetido_AcumulaConflitosEntreFormulariosESecao()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Item("RENDA", 0)], grupos: [Grupo("FAMILIA", 1, Campo("MEMBRO", 0))]).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        DadoColetado[] dados = [DadoColetadoDeTeste.Coletando("RENDA", 0).NaSecao("AUSENTE").Construir(), Item("RENDA", 2)];

        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            dados, FormularioDeTeste.CatalogoDeTeste, [Grupo("FAMILIA", 1, Campo("OUTRO", 0))]);

        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null), (DadoColetadoErrorCodes.DadoDuplicado, "grupos[0].codigo"),
            (DadoColetadoErrorCodes.DadoDuplicado, "itens[0].dadoCodigo"), (DadoColetadoErrorCodes.DadoDuplicado, "itens[1].dadoCodigo"),
            (EstruturaFormularioErrorCodes.ItemForaDeSecao, "itens[0].paginaCodigo"));
    }

    [Fact]
    public void DefinirDadosColetados_CodigoRepetido_MantemRecusaDeSecao()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        DadoColetado[] dados = [Item("A", 0), DadoColetadoDeTeste.Coletando("A", 1).NaSecao("AUSENTE").Construir()];

        Result resultado = processo.DefinirDadosColetados(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), dados, FormularioDeTeste.CatalogoDeTeste);

        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(
            GrafoFormularioErrorCodes.DadoDuplicado, EstruturaFormularioErrorCodes.ItemForaDeSecao);
    }

    [Fact]
    public void DefinirDadosColetados_IntegracaoCitada_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        CatalogoDosDadosCitados catalogo = FormularioDeTeste.CatalogoDeTeste with { DadosDeIntegracao = ["INTEGRACAO"] };

        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [Item("A", 0, "INTEGRACAO")], catalogo);

        resultado.Errors.Should().Contain(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoDeIntegracao);
    }

    [Fact]
    public void DefinirDadosColetados_SegundaOpcaoComUmaOpcaoDeCurso_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirOpcoesDeCurso(new(1, false)).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);

        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [Item("A", 0, "MODALIDADE_SEGUNDA_OPCAO")], FormularioDeTeste.CatalogoDeTeste);

        resultado.Errors.Should().Contain(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void DefinirDadosColetados_GrupoComCodigoDeDadoDerivado_Recusa()
    {
        Result resultado = NovoProcesso().DefinirItens([], grupos: [Grupo("IDADE_NA_DATA_DO_ENVIO", 0, Campo("MEMBRO", 0))]);

        resultado.Errors.Should().Contain(e => e.Error.Code == GrafoFormularioErrorCodes.DadoDuplicado);
    }

    [Fact]
    public void DefinirDadosColetados_GrupoForaDeSecao_Recusa()
    {
        Result resultado = NovoProcesso().DefinirItens([], grupos: [Grupo("COMPOSICAO", 0, secao: "INEXISTENTE", campos: Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(EstruturaFormularioErrorCodes.ItemForaDeSecao);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefinirDadosColetados_CitacaoDePaginaComEspacos_Recusa(bool grupo)
    {
        DadoColetado item = DadoColetadoDeTeste.Coletando("DADO", 0).NaSecao(" DADOS ").Construir();
        GrupoColetado grupoComPaginaInvalida = Grupo("GRUPO", 0, secao: " DADOS ", campos: Campo("MEMBRO", 0));

        Result resultado = NovoProcesso().DefinirItens(grupo ? [] : [item], grupos: grupo ? [grupoComPaginaInvalida] : []);

        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Error.Code.Should().Be(EstruturaFormularioErrorCodes.ItemForaDeSecao);
        erro.Field.Should().Be(grupo ? $"itens[{FormularioDeTeste.DadosBasicos().Count}].paginaCodigo" : "itens[0].paginaCodigo");
    }

    [Fact]
    public void DefinirFormulario_PaginasSemASecaoDoGrupo_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([], grupos: [Grupo("COMPOSICAO", 0, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]).IsSuccess.Should().BeTrue();
        PaginaDoFormulario[] semADeDados =
        [
            FormularioDeTeste.Paginas()[0],
            PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão", null, null).Value!,
        ];

        Result resultado = processo.DefinirFormulario(PapelDoFormularioDeTeste.Inscricao, null, null, semADeDados);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(EstruturaFormularioErrorCodes.ItemForaDeSecao);
    }

    [Fact]
    public void DefinirDadosColetados_InscricaoSemDadoCitadoPorCampoDeGrupoDaHabilitacao_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItensComFaseDeInscricao([Item("CONCORRER_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirItens(
            [], papel: PapelDoFormularioDeTeste.Habilitacao,
            grupos: [Grupo("COMPOSICAO", 0, Campo("RENDA_DO_MEMBRO", 0, citado: "CONCORRER_RENDA"))]).IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirItens([]);

        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void RemoverFormulario_RemoveOsGruposDoFormulario()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([], grupos: [Grupo("COMPOSICAO", 0, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]).IsSuccess.Should().BeTrue();

        processo.RemoverFormulario(PapelDoFormularioDeTeste.Inscricao).IsSuccess.Should().BeTrue();

        processo.GruposColetados.Should().BeEmpty();
    }

    [Fact]
    public void AplicarModeloDeFormulario_SubstituiOFormularioInteiro_InclusiveOsGrupos()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([], grupos: [Grupo("COMPOSICAO", 0, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]).IsSuccess.Should().BeTrue();
        CopiaDeModeloDeFormulario copia = new(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), new("Formulário", FormularioDeTeste.Paginas(), [Item("RENDA", 0)], [], []), [], OrigemDoModelo)
        { CatalogoDosDados = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio };

        processo.AplicarModeloDeFormulario(copia).IsSuccess.Should().BeTrue();

        processo.GruposColetados.Should().BeEmpty();
    }

    [Fact]
    public void AplicarModeloDeFormulario_CopiaComGrupo_GravaOGrupoComOsCampos()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao);
        CopiaDeModeloDeFormulario copia = new(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), new("Formulário", FormularioDeTeste.Paginas(), [Item("RENDA", 0)],
            [Grupo("COMPOSICAO", 1, Campo("PARENTESCO_MEMBRO_FAMILIA", 0), Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 1))], []), [], OrigemDoModelo)
        { CatalogoDosDados = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio };

        processo.AplicarModeloDeFormulario(copia).IsSuccess.Should().BeTrue();

        processo.GruposColetados.Single().Subitens.Select(static s => s.DadoCodigo).Should().Equal("PARENTESCO_MEMBRO_FAMILIA", "DECLARA_IRPF_MEMBRO_FAMILIA");
        processo.DadosColetados.ForaDoConjuntoBasico().Select(static f => f.DadoCodigo).Should().Equal("RENDA");
    }

    [Fact]
    public void AplicarModeloDeFormulario_ItemCitaCampoDoGrupoDaCopia_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao);
        CopiaDeModeloDeFormulario copia = new(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), new("Formulário", FormularioDeTeste.Paginas(), [Item("RENDA", 2, citado: "PARENTESCO_MEMBRO_FAMILIA")],
            [Grupo("COMPOSICAO", 0, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))], []), [], OrigemDoModelo)
        { CatalogoDosDados = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio };

        processo.AplicarModeloDeFormulario(copia)
            .Errors.Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo);
    }

    [Fact]
    public void AplicarModeloDeFormulario_CampoDeGrupoColetadoPorOutroFormulario_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Item("PARENTESCO_MEMBRO_FAMILIA", 0)]).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        CopiaDeModeloDeFormulario copia = new(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), new("Formulário", FormularioDeTeste.Paginas(), [],
            [Grupo("COMPOSICAO", 0, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))], []), [], OrigemDoModelo)
        { CatalogoDosDados = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio };

        processo.AplicarModeloDeFormulario(copia)
            .Errors.Should().ContainSingle().Which.Should().Match<FieldError>(static e => e.Field == "grupos[0].subitens[0].dadoCodigo" && e.Error.Code == DadoColetadoErrorCodes.DadoDuplicado);
    }

    [Theory]
    [InlineData("COMPOSICAO")]
    [InlineData("PARENTESCO_MEMBRO_FAMILIA")]
    public void AplicarModeloDeFormulario_ItemComCodigoDeGrupoDeOutroFormulario_Recusa(string codigo)
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([], papel: PapelDoFormularioDeTeste.Habilitacao, grupos: [Grupo("COMPOSICAO", 0, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))])
            .IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao);
        CopiaDeModeloDeFormulario copia = new(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), new("Formulário", FormularioDeTeste.Paginas(), [Item(codigo, 0)], [], []), [], OrigemDoModelo)
        { CatalogoDosDados = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio };

        Result resultado = processo.AplicarModeloDeFormulario(copia);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DadoColetadoErrorCodes.DadoDuplicado);
        processo.GruposColetados.Single().Subitens.Should().ContainSingle("a recusa deixa o grupo como estava");
    }

    [Theory]
    [InlineData("COMPOSICAO")]
    [InlineData("PARENTESCO_MEMBRO_FAMILIA")]
    public void DefinirRegrasDerivacao_ComCodigoDeGrupoOuDeCampo_Recusa(string codigo)
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Item("RENDA", 0)], grupos: [Grupo("COMPOSICAO", 1, Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]).IsSuccess.Should().BeTrue();
        ConfiguracaoDerivacaoDado derivacao = ConfiguracaoDerivacaoDado.Criar(
            codigo,
            [RegraDerivacaoConfigurada.Criar(0, "SIM", [CondicaoRegraDerivacao.Criar(0, "RENDA", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!])
            .Value!;

        Result resultado = processo.DefinirRegrasDerivacao([derivacao]);

        resultado.Error!.Code.Should().Be(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado);
        resultado.Error.Message.Should().NotContain(codigo);
    }

    [Fact]
    public void Vinculos_IncluemOsCamposEOsValoresCitadosPeloGrupo()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens(
            [Item("COR_RACA", 0)],
            grupos: [Grupo("COMPOSICAO", 1, exibicao: Predicado("COR_RACA", "PRETA"), campos: Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]).IsSuccess.Should().BeTrue();

        VinculosDeDados vinculos = ReferenciasVivas.Vinculos(processo.Declaracao());

        vinculos.Dados.Should().Contain("PARENTESCO_MEMBRO_FAMILIA");
        vinculos.Valores.Should().Contain(("COR_RACA", "PRETA"));
    }

    [Fact]
    public void ConstruirGrafoDependencia_CampoDoGrupo_EhGatadoPelasRegrasDoGrupo()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens(
            [Item("CONCORRER_RENDA", 0)],
            grupos: [Grupo("COMPOSICAO", 1, exibicao: Predicado("CONCORRER_RENDA", true), campos: Campo("PARENTESCO_MEMBRO_FAMILIA", 0))]).IsSuccess.Should().BeTrue();

        GrafoDependenciaConjunta grafo = CitacoesDosFormularios.ConstruirGrafoDependencia(processo.Declaracao()).Value!;

        grafo.Dependencias.Should().Contain(new DependenciaEntrePartes(
            MotivoDaDependencia.CondicionaExibicao, new ParteDaConfiguracao(TipoDeParteDaConfiguracao.Dado, "CONCORRER_RENDA"), new ParteDaConfiguracao(TipoDeParteDaConfiguracao.Campo, "PARENTESCO_MEMBRO_FAMILIA")));
    }

    private static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar(
        "PS Grupos", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static DadoColetado Item(string dado, int ordem, string? citado = null) => DadoColetadoDeTeste.Coletando(dado, ordem)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ExibidoQuando(Exibicao(citado))
        .Construir();

    private static DadoColetado Campo(string dado, int ordem, string? citado = null) => DadoColetadoDeTeste.Coletando(dado, ordem)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ExibidoQuando(Exibicao(citado))
        .Construir();

    private static PredicadoDnf? Exibicao(string? citado) =>
        citado is null ? null : ExibicaoDeTeste.Quando(citado, Operador.Igual, true);

    private static PredicadoDnf Predicado(string dado, object valor) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!)]).Value!;

    private static GrupoColetado Grupo(
        string codigo, int ordem, params DadoColetado[] campos) => Grupo(codigo, ordem, secao: FormularioDeTeste.Secao, exibicao: null, campos: campos);

    private static GrupoColetado Grupo(
        string codigo, int ordem, string secao = FormularioDeTeste.Secao, PredicadoDnf? exibicao = null, params DadoColetado[] campos) =>
        GrupoColetadoDeTeste.Agrupando(codigo, ordem).NaSecao(secao).ExibidoQuando(exibicao).ComCampos(campos).Construir();
}
