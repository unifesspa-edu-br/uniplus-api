namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os valores que o candidato pode escolher em cada dado de seleção coletado. A oferta vazia de um dado de
/// escopo-processo é recusa da conferência da configuração (<c>ProcessoSeletivo.DadoColetadoSemValoresOfertados</c>), que
/// a conferência julga antes de canonicalizar; o resolvedor só recusa o dado do catálogo sem valor vigente.
/// </summary>
public sealed class ResolvedorValoresSelecionaveisCongeladosTests
{
    private static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar(
        "PS Resolvedor", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static DadoCandidatoView DadoCategoricoDeEscopoProcesso(string codigo) => new(
        Id: Guid.CreateVersion7(),
        Codigo: codigo,
        Nome: codigo,
        Descricao: "Descrição do dado.",
        Dominio: CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao),
        Origem: CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado),
        Cardinalidade: CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores),
        ValoresDominio: null,
        PontoResolucao: "INSCRICAO",
        Binding: $"CAMPO_FORMULARIO:{codigo}",
        ValoresDominioDeclarados: null, FonteValores: CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> ResolverOsDados(ProcessoSeletivo processo, params string[] dados) =>
        ResolvedorValoresSelecionaveisCongelados.Resolver(
            processo, dados.ToDictionary(static f => f, DadoCategoricoDeEscopoProcesso, StringComparer.Ordinal));

    private static IReadOnlyList<ValorDominioDeclaradoCongelado>? ValoresCongeladosDe(ProcessoSeletivo processo, DadoCandidatoView dado) =>
        ResolvedorValoresSelecionaveisCongelados.Resolver(
            processo, new Dictionary<string, DadoCandidatoView>(StringComparer.Ordinal) { [dado.Codigo] = dado }).Value![dado.Codigo];

    private static void ColetarNaHabilitacao(ProcessoSeletivo processo, params DadoColetado[] dados) =>
        processo.DefinirItens(dados, papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

    private static DadoColetado CampoDeSelecaoComOpcoesDoProcesso(string codigo, int ordem, string rotulo) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem)
            .ComRotulo(rotulo)
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso)
            .Construir();

    [Fact(DisplayName = "Resolver congela, para dado de fonte do processo, as opções que o processo declarou, na ordem declarada")]
    public void Resolver_DadoDeFonteDoProcesso_CongelaAsOpcoesDeclaradas()
    {
        ProcessoSeletivo processo = NovoProcesso();
        ColetarNaHabilitacao(processo, CampoDeSelecaoComOpcoesDoProcesso("DADO_OPCAO_DE_TESTE", 0, "Dado de opção do processo"));
        processo.DefinirOpcoesSemLimites(
            "DADO_OPCAO_DE_TESTE",
            [OpcaoDoDado.Criar("DADO_OPCAO_DE_TESTE", "2025", "Opção 2025", 0).Value!,
             OpcaoDoDado.Criar("DADO_OPCAO_DE_TESTE", "2024", "Opção 2024", 1).Value!]).IsSuccess.Should().BeTrue();

        IReadOnlyList<ValorDominioDeclaradoCongelado>? valores = ValoresCongeladosDe(processo, DadoCategoricoDeEscopoProcesso("DADO_OPCAO_DE_TESTE"));

        valores!.Select(static v => v.Codigo).Should().Equal("2025", "2024");
        valores![0].Descricao.Should().Be("Opção 2025");
    }

    private static ProcessoSeletivo ProcessoComListaDeEsperaFormadaPelaFonte(string[] opcoesDaFonte)
    {
        ProcessoSeletivo processo = NovoProcesso();
        DadoColetado listaDeEspera = DadoColetadoDeTeste.Coletando("OPCAO_LISTA_ESPERA", 1)
            .ComRotulo("Lista de espera")
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso)
            .ComRestricoes(new OpcoesDasRespostas(["OPCAO_CURSO_1"]))
            .Construir();
        ColetarNaHabilitacao(processo, CampoDeSelecaoComOpcoesDoProcesso("OPCAO_CURSO_1", 0, "1ª opção"), listaDeEspera);
        DefinirAsOpcoesDeclaradas(processo, opcoesDaFonte);

        return processo;
    }

    private static void DefinirAsOpcoesDeclaradas(ProcessoSeletivo processo, string[] opcoesDaFonte)
    {
        processo.DefinirOpcoesSemLimites("OPCAO_CURSO_1",
            [.. opcoesDaFonte.Select(static (o, i) => OpcaoDoDado.Criar("OPCAO_CURSO_1", o, o, i).Value!)])
            .IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesSemLimites("OPCAO_LISTA_ESPERA",
            [OpcaoDoDado.Criar("OPCAO_LISTA_ESPERA", "MEDICINA", "MEDICINA", 0).Value!])
            .IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "Resposta de campo que forma as opções de outro precisa ser opção desse outro na publicação")]
    [InlineData(new[] { "MEDICINA" }, true)]
    [InlineData(new[] { "MEDICINA", "DIREITO" }, false)]
    public void Resolver_OpcoesDasRespostas_ExigemAsOpcoesDaFonteNoAlvo(string[] opcoesDaFonte, bool aceita)
    {
        ProcessoSeletivo processo = ProcessoComListaDeEsperaFormadaPelaFonte(opcoesDaFonte);

        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> resultado =
            ResolverOsDados(processo, "OPCAO_CURSO_1", "OPCAO_LISTA_ESPERA");

        if (aceita)
        {
            resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        }
        else
        {
            resultado.Error!.Code.Should().Be(ItemFormularioErrorCodes.OpcoesDeOutroDominio);
            resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("formularios[0].itens[1].restricoes");
        }
    }

    [Fact(DisplayName = "Resolver congela, para dado de fonte dos municípios do FADA, os municípios da área em ordem de nome")]
    public void Resolver_DadoDosMunicipiosDoFada_CongelaOsMunicipiosDaArea()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirFada(aplica: true, configuracao: ConfiguracaoDoFada.Criar(RegrasDoCatalogoDeTeste.FadaMultiplicativo.Referencia(), 1.20m, null, null, new BaseLegalCongelada(Guid.NewGuid(), "PORTARIA_UNIFESSPA_NO_2514_2023", "PORTARIA", "Portaria Unifesspa nº 2514/2023", "Institui inclusão regional", [("1505536", "Parauapebas", "PA"), ("1504208", "Marabá", "PA"), ("1500131", "Água Azul do Norte", "PA")])).Value!).IsSuccess.Should().BeTrue();
        ColetarNaHabilitacao(processo, DadoColetadoDeTeste.Coletando("MUNICIPIO_EM_AREA_FADA", 0)
            .ComRotulo("Município")
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComOrigem(OrigemValoresColeta.MunicipiosDoFada)
            .Construir());

        IReadOnlyList<ValorDominioDeclaradoCongelado>? valores = ValoresCongeladosDe(
            processo, DadoCategoricoDeEscopoProcesso("MUNICIPIO_EM_AREA_FADA") with { FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.MunicipiosDoFada) });

        valores!.Select(static v => (v.Codigo, v.Descricao)).Should().Equal(
            ("1500131", "Água Azul do Norte/PA"), ("1504208", "Marabá/PA"), ("1505536", "Parauapebas/PA"));
    }

    [Fact(DisplayName = "Resolver congela, para dado de fonte das UFs do Geo, as 27 UFs pela sigla, em ordem de nome")]
    public void Resolver_DadoDasUfsDoGeo_CongelaAsVinteESeteUfs()
    {
        ProcessoSeletivo processo = NovoProcesso();
        ColetarNaHabilitacao(processo, CampoDeUfDeNascimento());

        IReadOnlyList<ValorDominioDeclaradoCongelado>? valores = ValoresCongeladosDe(
            processo, DadoCategoricoDeEscopoProcesso("NATURALIDADE_UF") with { Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.UnidadesFederativas) });

        valores.Should().HaveCount(27);
        valores!.Take(4).Select(static v => (v.Codigo, v.Descricao)).Should().Equal(("AC", "Acre"), ("AL", "Alagoas"), ("AP", "Amapá"), ("AM", "Amazonas"));
        valores.Select(static v => v.Ordem).Should().BeInAscendingOrder();
        valores.Select(static v => v.Codigo).Where(static c => c is "PA" or "PB" or "PR" or "SC" or "SP" or "SE")
            .Should().Equal(["PA", "PB", "PR", "SC", "SP", "SE"], "a ordem é alfabética sem acento: Pará, Paraíba, Paraná; Santa Catarina, São Paulo, Sergipe");
    }

    private static ProcessoSeletivo ProcessoComTipoDeDeficienciaColetado()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens(
            [DadoColetadoDeTeste.Coletando("TIPO_DEFICIENCIA", 0)
                .ComRotulo("Tipo de deficiência")
                .DoTipo(TipoDeCampo.EscolhaMultipla)
                .ComClassificacao("SENSIVEL")
                .Construir()], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static Dictionary<string, DadoCandidatoView> CatalogoComTiposDeDeficiencia(bool soTiposRemovidos) =>
        new(StringComparer.Ordinal)
        {
            ["TIPO_DEFICIENCIA"] = DadoCategoricoDeEscopoProcesso("TIPO_DEFICIENCIA") with
            {
                FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.TiposDeDeficiencia),
                ValoresDominioDeclarados = soTiposRemovidos ? [new DadoValorDominioViewItem("TEA", "Transtorno do espectro autista", 0, Ativo: false)] : null,
            },
        };

    [Theory(DisplayName = "Resolver recusa o tipo de deficiência quando o cadastro de tipos não tem tipo ativo, dizendo onde corrigir")]
    [InlineData(false)]
    [InlineData(true)]
    public void Resolver_TipoDeficienciaSemTipoAtivoNoCadastro_RecusaApontandoOCadastro(bool soTiposRemovidos)
    {
        ProcessoSeletivo processo = ProcessoComTipoDeDeficienciaColetado();

        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> resultado =
            ResolvedorValoresSelecionaveisCongelados.Resolver(processo, CatalogoComTiposDeDeficiencia(soTiposRemovidos));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.DadoColetadoSemValoresOfertados");
        resultado.Error.Message.Should().Contain("cadastro de tipos de deficiência");
        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("formularios[0].itens[0].dadoCodigo");
    }

    [Fact(DisplayName = "Resolver recusa os campos na ordem do documento, e não na ordem em que o processo os guarda")]
    public void Resolver_CamposSemOfertaDefinidosForaDeOrdem_RecusaPelaPosicaoNoDocumento()
    {
        ProcessoSeletivo processo = ProcessoComDoisCamposDeSelecao(ordemDoPrimeiro: 1, ordemDoSegundo: 0);

        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> resultado =
            ResolvedorValoresSelecionaveisCongelados.Resolver(processo, CatalogoSemValores("CAMPO_A", "CAMPO_B"));

        resultado.Errors.Select(static e => e.Field).Should().Equal(
            "formularios[0].itens[0].dadoCodigo", "formularios[0].itens[1].dadoCodigo");
        resultado.Errors.Select(static e => e.Error.Message).Should().SatisfyRespectively(
            static primeira => primeira.Should().Contain("'CAMPO_B'"),
            static segunda => segunda.Should().Contain("'CAMPO_A'"));
    }

    private static ProcessoSeletivo ProcessoComDoisCamposDeSelecao(int ordemDoPrimeiro, int ordemDoSegundo)
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens(
            [CampoDeSelecao("CAMPO_A", ordemDoPrimeiro), CampoDeSelecao("CAMPO_B", ordemDoSegundo)], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static DadoColetado CampoDeSelecao(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .DoTipo(TipoDeCampo.EscolhaUnica)
        .Construir();

    private static Dictionary<string, DadoCandidatoView> CatalogoSemValores(params string[] dados) =>
        dados.ToDictionary(static f => f, static f => DadoCategoricoDeEscopoProcesso(f) with { FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo) }, StringComparer.Ordinal);

    [Fact(DisplayName = "Resolver devolve lista vazia para CONDICAO_ATENDIMENTO sem nenhuma condição ofertada: a recusa é da conferência da configuração")]
    public void Resolver_CondicaoAtendimentoSemOferta_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [], []).Value!)
            .IsSuccess.Should().BeTrue();
        ColetarNaHabilitacao(processo, CampoDeCondicaoDeAtendimento());

        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> resultado = ResolverOsDados(processo, "CONDICAO_ATENDIMENTO");

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!["CONDICAO_ATENDIMENTO"].Should().BeEmpty();
    }

    [Fact(DisplayName = "Resolver aceita CONDICAO_ATENDIMENTO coletável com condição ofertada e devolve lista não vazia")]
    public void Resolver_CondicaoAtendimentoComOferta_Aceita()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirAtendimentoEspecializado(
            AtendimentoEspecializado.Criar(
                [CondicaoOfertada.Criar(Guid.CreateVersion7(), "PCD", "Pessoa com deficiência")], [], []).Value!).IsSuccess.Should().BeTrue();
        ColetarNaHabilitacao(processo, CampoDeCondicaoDeAtendimento());

        IReadOnlyList<ValorDominioDeclaradoCongelado>? valores =
            ValoresCongeladosDe(processo, DadoCategoricoDeEscopoProcesso("CONDICAO_ATENDIMENTO"));

        valores.Should().ContainSingle(v => v.Codigo == "PCD");
    }

    private static DadoColetado CampoDeUfDeNascimento() => DadoColetadoDeTeste.Coletando("NATURALIDADE_UF", 0)
        .ComRotulo("UF de nascimento")
        .DoTipo(TipoDeCampo.EscolhaUnica)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComOrigem(OrigemValoresColeta.UnidadesFederativas)
        .Construir();

    private static DadoColetado CampoDeCondicaoDeAtendimento() => DadoColetadoDeTeste.Coletando("CONDICAO_ATENDIMENTO", 0)
        .ComRotulo("Condição de atendimento")
        .DoTipo(TipoDeCampo.EscolhaMultipla)
        .Construir();
}
