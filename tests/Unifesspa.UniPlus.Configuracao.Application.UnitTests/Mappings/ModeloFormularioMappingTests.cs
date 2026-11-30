namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Mappings;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ModeloFormularioMappingTests
{
    private static readonly Guid TermoId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly QuantidadesDosDadosCitados DadosDeUmValor = QuantidadesDeTeste.DeUmValor("QUILOMBOLA", "BAIXA_RENDA");
    private static readonly Guid VersaoId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact(DisplayName = "O conteúdo com todos os opcionais presentes vira a entrada com cada parte no seu campo")]
    public void ParaEntrada_ConteudoComOpcionaisPresentes_ProjetaCadaParteNoSeuCampo()
    {
        ConteudoDoModeloInput entrada = ConteudoCompleto().ParaEntrada();

        Serializar(entrada).Should().Be(Serializar(EntradaCompleta()));
    }

    [Fact(DisplayName = "O conteúdo com os opcionais ausentes vira a entrada com os opcionais nulos e as listas vazias")]
    public void ParaEntrada_ConteudoComOpcionaisAusentes_ProjetaNuloEListaVazia()
    {
        ConteudoDoModeloInput entrada = ConteudoMinimo().ParaEntrada();

        Serializar(entrada).Should().Be(Serializar(EntradaMinima()));
    }

    [Fact(DisplayName = "O conteúdo sem conjunto de documentos vira a entrada com as listas de documentos e de grupos vazias")]
    public void ParaEntrada_ConteudoSemConjuntoDeDocumentos_ProjetaListasVazias()
    {
        ConteudoDoModeloInput entrada = (ConteudoMinimo() with { ConjuntoDeDocumentos = null }).ParaEntrada();

        entrada.ConjuntoDeDocumentos!.DocumentosExigidos.Should().BeEmpty();
        entrada.ConjuntoDeDocumentos.GruposDeDocumentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O grupo de documentos vai para a entrada e para a leitura com a quantidade, o indeferimento e os documentos dele")]
    public void ParaEntradaEToDto_GrupoDeDocumentos_ProjetaQuantidadeIndeferimentoEDocumentos()
    {
        ConteudoDoModelo conteudo = ConteudoMinimo() with { ConjuntoDeDocumentos = new([], [GrupoDeDocumentosCompleto(), GrupoDeDocumentosSemIndeferimento()]) };

        ConjuntoDeDocumentosDoModeloInput entrada = conteudo.ParaEntrada().ConjuntoDeDocumentos!;
        ConjuntoDeDocumentosDoModeloDto leitura = conteudo.ToDto(DadosDeUmValor).ConjuntoDeDocumentos;

        entrada.GruposDeDocumentos!.Select(static g => (g.QuantidadeMinima, g.Indeferimento?.ConsequenciaDoDescumprimento, g.Documentos!.Count)).Should().Equal((2, "RETIRA_A_MODALIDADE", 2), (null, null, 1));
        entrada.GruposDeDocumentos![0].Indeferimento!.BasesLegais!.Should().ContainSingle().Which!.Referencia.Should().Be("Lei 12.711/2012");
        leitura.GruposDeDocumentos.Select(static g => (g.QuantidadeMinima, g.Indeferimento?.ConsequenciaDoDescumprimento, g.Documentos.Count)).Should().Equal((2, "RETIRA_A_MODALIDADE", 2), (null, null, 1));
        leitura.GruposDeDocumentos[0].Indeferimento!.BasesLegais.Should().ContainSingle().Which.Referencia.Should().Be("Lei 12.711/2012");
    }

    [Fact(DisplayName = "O conteúdo completo na leitura tem o mesmo JSON da entrada que a escrita recebe")]
    public void ToDto_ConteudoCompleto_TemOMesmoJsonDaEntradaDaEscrita()
    {
        ConteudoDoModeloDto leitura = ConteudoCompleto().ToDto(DadosDeUmValor);

        JsonNode? lida = ComSoOCodigoNoLugarDeCodigoERotulo(JsonSerializer.SerializeToNode(leitura));

        JsonNode.DeepEquals(lida, JsonSerializer.SerializeToNode(EntradaCompleta())).Should().BeTrue();
    }

    [Fact(DisplayName = "O tipo de cada restrição do conteúdo lido sai com o código e o rótulo do catálogo")]
    public void ToDto_RestricoesDoItem_LevamOCodigoEORotuloDoCatalogo()
    {
        ConteudoDoModeloDto leitura = ConteudoCompleto().ToDto(DadosDeUmValor);

        IReadOnlyList<RestricaoValorDto> restricoes = leitura.Itens.SelectMany(static i => i.Regras.Restricoes).ToList();

        restricoes.Select(static r => r.Tipo.Codigo).Should().Equal("FAIXA_NUMERICA", "OPCOES_DAS_RESPOSTAS");
        restricoes.Select(static r => r.Tipo.Rotulo).Should().Equal(
            CatalogoDe<TipoRestricaoValor>.Todos().Where(static c => c.Codigo is "FAIXA_NUMERICA" or "OPCOES_DAS_RESPOSTAS").Select(static c => c.Rotulo));
    }

    [Fact(DisplayName = "O tipo e o bloco de cada página do conteúdo lido saem com o código e o rótulo do catálogo; a seção sai sem bloco")]
    public void ToDto_PaginasDoModelo_LevamOTipoEOBlocoComRotuloDoCatalogo()
    {
        IReadOnlyList<PaginaDoFormularioDto> paginas = ConteudoCompleto().ToDto(DadosDeUmValor).Paginas;

        paginas.Select(static p => p.Tipo.Codigo).Should().Equal("SECAO", "BLOCO");
        paginas.Select(static p => p.Tipo.Rotulo).Should().Equal(RotulosDoCatalogo<TipoPaginaFormulario>("SECAO", "BLOCO"));
        paginas[0].Bloco.Should().BeNull();
        paginas[1].Bloco!.Codigo.Should().Be("REVISAO_E_ACEITE");
        paginas[1].Bloco!.Rotulo.Should().Be(RotulosDoCatalogo<BlocoSistema>("REVISAO_E_ACEITE").Single());
    }

    [Fact(DisplayName = "O tipo de campo e o tipo da obrigatoriedade de cada item lido saem com o código e o rótulo do catálogo")]
    public void ToDto_ItemDoModelo_LevaOTipoDeCampoEODaObrigatoriedadeComRotuloDoCatalogo()
    {
        ItemDoModeloDto item = ConteudoCompleto().ToDto(DadosDeUmValor).Itens.Single();

        item.Apresentacao.TipoDeCampo.Codigo.Should().Be("NUMERO");
        item.Apresentacao.TipoDeCampo.Rotulo.Should().Be(RotulosDoCatalogo<TipoDeCampo>("NUMERO").Single());
        item.Regras.Obrigatoriedade.Tipo.Codigo.Should().Be("QUANDO");
        item.Regras.Obrigatoriedade.Tipo.Rotulo.Should().Be(RotulosDoCatalogo<TipoObrigatoriedade>("QUANDO").Single());
    }

    private static IEnumerable<string> RotulosDoCatalogo<TEnum>(params string[] codigos)
        where TEnum : struct, Enum =>
        codigos.Select(codigo => CatalogoDe<TEnum>.Todos().Single(c => c.Codigo == codigo).Rotulo);

    /// <summary>A leitura traz código e rótulo onde a entrada traz só o código; trocar um pelo outro dá o JSON da entrada.</summary>
    private static JsonNode? ComSoOCodigoNoLugarDeCodigoERotulo(JsonNode? no) => no switch
    {
        JsonObject objeto when objeto.Count == 2 && objeto["Codigo"] is { } codigo && objeto.ContainsKey("Rotulo") => codigo.DeepClone(),
        JsonObject objeto => new JsonObject(objeto.Select(static p => KeyValuePair.Create(p.Key, ComSoOCodigoNoLugarDeCodigoERotulo(p.Value)))),
        JsonArray lista => new JsonArray([.. lista.Select(static f => ComSoOCodigoNoLugarDeCodigoERotulo(f))]),
        _ => no?.DeepClone(),
    };

    [Fact(DisplayName = "O conteúdo mínimo na leitura traz os blocos presentes: listas vazias, exibição nula e documentos sem condição")]
    public void ToDto_ConteudoMinimo_TrazOsBlocosPresentes()
    {
        ConteudoDoModeloDto leitura = ConteudoMinimo().ToDto(DadosDeUmValor);

        leitura.Pressupostos.Should().BeEmpty();
        leitura.Itens.Single().Regras.Exibicao.Should().BeNull();
        leitura.ConjuntoDeDocumentos.DocumentosExigidos.Single().Quando.Should().BeNull();
        leitura.ConjuntoDeDocumentos.DocumentosExigidos.Single().PorOpcao.Should().BeNull();
    }

    [Fact(DisplayName = "Os requisitos escolhidos vão para a entrada com o código de cada enum e a fase pelo código")]
    public void ParaEntrada_RequisitosEscolhidos_ProjetaOsCodigos()
    {
        ConteudoDoModelo conteudo = ConteudoComRequisitosEscolhidos();

        RequisitosDoDocumentoDoModeloInput requisitos = conteudo.ParaEntrada().ConjuntoDeDocumentos!.DocumentosExigidos!.Single().Requisitos!;

        requisitos.Should().Be(RequisitosDoDocumentoDoModeloBuilder.AindaNaoEscolhidos()
            .ComPrazoDe(90, "DIAS", RequisitosDoDocumentoDoModeloBuilder.NoInicioDaFase("HABILITACAO"))
            .ExigindoValidadeNa(new DataDeReferenciaDoDocumentoDoModeloInput("DATA_ESPECIFICA", new DateOnly(2027, 2, 1), null)).Construir());
    }

    [Fact(DisplayName = "Os requisitos escolhidos na leitura trazem código e rótulo de cada enum")]
    public void ToDto_RequisitosEscolhidos_TrazCodigoERotulo()
    {
        ConteudoDoModelo conteudo = ConteudoComRequisitosEscolhidos();

        RequisitosDoDocumentoDoModeloDto requisitos = conteudo.ToDto(DadosDeUmValor).ConjuntoDeDocumentos.DocumentosExigidos.Single().Requisitos;

        requisitos.PrazoDeEmissao!.Escolha.Codigo.Should().Be("COM_PRAZO");
        requisitos.PrazoDeEmissao.Escolha.Rotulo.Should().NotBeNullOrWhiteSpace();
        requisitos.PrazoDeEmissao.Unidade!.Codigo.Should().Be("DIAS");
        requisitos.PrazoDeEmissao.Referencia!.Tipo.Codigo.Should().Be("INICIO_DA_FASE");
        requisitos.PrazoDeEmissao.Referencia.FaseCodigo.Should().Be("HABILITACAO");
        requisitos.PrazoDeEmissao.EfeitoForaDoPrazo!.Codigo.Should().Be("RECUSAR_DOCUMENTO");
        requisitos.Validade!.Escolha.Codigo.Should().Be("EXIGE_DOCUMENTO_VALIDO");
        requisitos.Validade.Referencia!.Data.Should().Be(new DateOnly(2027, 2, 1));
        requisitos.Validade.EfeitoDoVencimento!.Codigo.Should().Be("ACEITAR_COM_AVISO");
    }

    [Fact(DisplayName = "Os requisitos ainda não escolhidos na leitura trazem o prazo e a validade nulos")]
    public void ToDto_RequisitosAindaNaoEscolhidos_TrazPrazoEValidadeNulos()
    {
        RequisitosDoDocumentoDoModeloDto requisitos = ConteudoMinimo().ToDto(DadosDeUmValor).ConjuntoDeDocumentos.DocumentosExigidos.Single().Requisitos;

        requisitos.PrazoDeEmissao.Should().BeNull();
        requisitos.Validade.Should().BeNull();
    }

    [Fact(DisplayName = "O conteúdo nulo é recusado")]
    public void ParaEntrada_ConteudoNulo_Lanca()
    {
        Action projetar = () => ((ConteudoDoModelo)null!).ParaEntrada();

        projetar.Should().Throw<ArgumentNullException>();
    }

    private static RequisitosDoDocumentoDoModeloInput NenhumaEscolha { get; } = RequisitosDoDocumentoDoModeloBuilder.AindaNaoEscolhidos().Construir();

    private static string Serializar(ConteudoDoModeloInput entrada) => JsonSerializer.Serialize(entrada);

    private static ConteudoDoModelo ConteudoCompleto() => new(
        "Inscrição Medicina",
        [PaginaCompleta(), new PaginaDoModelo("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null)],
        [ItemCompleto()],
        [new TermoDoModelo(
            "TERMO_USO", 0, TermoId, VersaoId,
            new ExibicaoEObrigatoriedade(Quando("QUILOMBOLA", true), Obrigatoriedade.Quando(Quando("BAIXA_RENDA", true))))],
        ["COR_RACA"],
        [GrupoCompleto()],
        new ConjuntoDeDocumentosDoModelo([DocumentoCompleto()], [GrupoDeDocumentosCompleto(), GrupoDeDocumentosSemIndeferimento()]));

    private static ConteudoDoModelo ConteudoMinimo() => new(
        null,
        [new PaginaDoModelo("DADOS", 0, TipoPaginaFormulario.Secao, null, "Dados", null, null, null)],
        [ItemMinimo("QUILOMBOLA", 0)],
        [new TermoDoModelo("TERMO_USO", 0, TermoId, VersaoId, new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Sempre))],
        [],
        [new GrupoDoModelo(
            "FAMILIA", 0, null, "Família", new OcorrenciasDoGrupo(1, null, IncluiCandidato: false), new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Nunca), [ItemMinimo("PARENTESCO_MEMBRO_FAMILIA", 0)])],
        new ConjuntoDeDocumentosDoModelo(
            [new DocumentoExigidoDoModelo("INSCRICAO", "RG", null, new IndeferimentoDoDocumentoDoModelo(true, "ELIMINA_DO_PROCESSO", []), RequisitosDoDocumentoDoModelo.AindaNaoEscolhidos)], []));

    private static ConteudoDoModelo ConteudoComRequisitosEscolhidos() =>
        ConteudoMinimo() with { ConjuntoDeDocumentos = new([ConteudoMinimo().Documentos.DocumentosExigidos.Single() with { Requisitos = RequisitosEscolhidos() }], []) };

    private static RequisitosDoDocumentoDoModelo RequisitosEscolhidos() => new(
        new PrazoDeEmissaoDoModelo(
            EscolhaDoPrazoDeEmissao.ComPrazo, 90, UnidadeDoPrazoDeEmissao.Dias,
            new DataDeReferenciaDoDocumentoDoModelo(TipoDaDataDeReferencia.InicioDaFase, "HABILITACAO", null), EfeitoNaAnaliseDoDocumento.RecusarDocumento),
        new ValidadeDoDocumentoDoModelo(
            EscolhaDaValidade.ExigeDocumentoValido,
            new DataDeReferenciaDoDocumentoDoModelo(TipoDaDataDeReferencia.DataEspecifica, null, new DateOnly(2027, 2, 1)),
            EfeitoNaAnaliseDoDocumento.AceitarComAviso));

    private static PaginaDoModelo PaginaCompleta() => new(
        "DADOS", 0, TipoPaginaFormulario.Secao, null, "Dados", "Dados do candidato", "Confira os dados", Quando("QUILOMBOLA", true));

    private static ItemDoModelo ItemCompleto() => new(
        "RENDA",
        1,
        "DADOS",
        new ApresentacaoDoCampo("Renda familiar", TipoDeCampo.Numero, "Some a renda de todos", pedirConfirmacao: true),
        "LIVRE",
        new RegrasDoCampo(
            Quando("QUILOMBOLA", true),
            Obrigatoriedade.Quando(Quando("BAIXA_RENDA", true)),
            [new FaixaNumerica(0, 10), new OpcoesDasRespostas(["COR_RACA"])],
            new Impedimento(Quando("BAIXA_RENDA", false), "Renda acima do limite")));

    private static ItemDoModelo ItemMinimo(string dadoCodigo, int ordem) =>
        new(dadoCodigo, ordem, null, new ApresentacaoDoCampo("Pergunta", TipoDeCampo.SimOuNao), null, new RegrasDoCampo(null, Obrigatoriedade.Sempre, []));

    private static GrupoDoModelo GrupoCompleto() => new(
        "FAMILIA", 2, "DADOS", "Composição familiar", new OcorrenciasDoGrupo(1, 5, true),
        new ExibicaoEObrigatoriedade(Quando("QUILOMBOLA", true), Obrigatoriedade.Quando(Quando("BAIXA_RENDA", true))),
        [ItemMinimo("PARENTESCO_MEMBRO_FAMILIA", 0), ItemMinimo("RENDA_MEMBRO", 1)]);

    private static DocumentoExigidoDoModelo DocumentoCompleto() => new(
        "HABILITACAO", "CERTIDAO", Quando("QUILOMBOLA", true),
        new IndeferimentoDoDocumentoDoModelo(
            false, "RETIRA_A_MODALIDADE",
            [new BaseLegalDoModelo("Lei 12.711/2012", "NACIONAL", "VIGENTE", "Art. 3"), new BaseLegalDoModelo("Portaria 18/2012", "NACIONAL", "VIGENTE", null)]),
        RequisitosDoDocumentoDoModelo.AindaNaoEscolhidos,
        new ExigenciaPorOpcao("OPCAO_DE_CURSO", ["MEDICINA"]));

    private static GrupoDeDocumentosDoModelo GrupoDeDocumentosCompleto() => new(
        2,
        new IndeferimentoDoGrupoDeDocumentosDoModelo("RETIRA_A_MODALIDADE", [new BaseLegalDoModelo("Lei 12.711/2012", "NACIONAL", "VIGENTE", "Art. 3")]),
        [DocumentoCompleto(), DocumentoCompleto() with { TipoDocumentoCodigo = "RG" }]);

    private static GrupoDeDocumentosDoModelo GrupoDeDocumentosSemIndeferimento() => new(null, null, [DocumentoCompleto()]);

    private static ConteudoDoModeloInput EntradaCompleta() => new(
        [PaginaCompletaNaEntrada(), EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 1, "REVISAO_E_ACEITE").ComTitulo("Revisão").Construir()],
        [ItemCompletoNaEntrada()],
        [
            EntradaDoTermoExigidoDeTeste.Exigindo("TERMO_USO").DaVersao(TermoId, VersaoId).ExibidoQuando(QuandoNaEntrada("QUILOMBOLA", true))
                .ComObrigatoriedade("QUANDO", QuandoNaEntrada("BAIXA_RENDA", true)).Construir(),
        ],
        ["COR_RACA"],
        [GrupoCompletoNaEntrada()],
        "Inscrição Medicina",
        ConjuntoDeDocumentosDoModeloBuilder.Vazio()
            .ComDocumentos(DocumentoCompletoNaEntrada())
            .ComGrupos(GrupoDeDocumentosCompletoNaEntrada(), ConjuntoDeDocumentosDoModeloBuilder.Grupo(null, DocumentoCompletoNaEntrada()))
            .Construir());

    private static ConteudoDoModeloInput EntradaMinima() => new(
        [EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir()],
        [ItemMinimoNaEntrada("QUILOMBOLA", 0)],
        [EntradaDoTermoExigidoDeTeste.Exigindo("TERMO_USO").DaVersao(TermoId, VersaoId).Construir()],
        [],
        [EntradaDoGrupoColetadoDeTeste.Compondo("FAMILIA").ComRotulo("Família").ComOcorrencias(1)
            .ComCampos(ItemMinimoNaEntrada("PARENTESCO_MEMBRO_FAMILIA", 0)).Construir()],
        ConjuntoDeDocumentos: ConjuntoDeDocumentosDoModeloBuilder.SoDocumentos(
            new DocumentoExigidoDoModeloInput("INSCRICAO", "RG", new IndeferimentoDoDocumentoDoModeloInput(true, "ELIMINA_DO_PROCESSO", []), null, NenhumaEscolha)));

    private static PaginaDoFormularioInput PaginaCompletaNaEntrada() =>
        EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").ComDescricao("Dados do candidato").ComAviso("Confira os dados")
            .ExibidaQuando(QuandoNaEntrada("QUILOMBOLA", true)).Construir();

    private static DadoColetadoInput ItemCompletoNaEntrada() =>
        EntradaDoDadoColetadoDeTeste.Coletando("RENDA", 1)
            .ComRotulo("Renda familiar").DoTipo("NUMERO").ComAjuda("Some a renda de todos").PedindoConfirmacao().NaSecao("DADOS")
            .ExibidoQuando(QuandoNaEntrada("QUILOMBOLA", true))
            .ComObrigatoriedade("QUANDO", QuandoNaEntrada("BAIXA_RENDA", true))
            .ComRestricoes(new RestricaoValorInput("FAIXA_NUMERICA", 0, 10), new RestricaoValorInput("OPCOES_DAS_RESPOSTAS", Dados: ["COR_RACA"]))
            .ComImpedimento(new ImpedimentoInput(QuandoNaEntrada("BAIXA_RENDA", false), "Renda acima do limite"))
            .Construir();

    private static DadoColetadoInput ItemMinimoNaEntrada(string dadoCodigo, int ordem) =>
        EntradaDoDadoColetadoDeTeste.Coletando(dadoCodigo, ordem).ComRotulo("Pergunta").ComRestricoes().Construir();

    private static GrupoColetadoInput GrupoCompletoNaEntrada() =>
        EntradaDoGrupoColetadoDeTeste.Compondo("FAMILIA", 2).ComRotulo("Composição familiar").NaSecao("DADOS")
            .ComOcorrencias(1, 5).IncluindoOCandidato().ExibidoQuando(QuandoNaEntrada("QUILOMBOLA", true))
            .ComObrigatoriedade("QUANDO", QuandoNaEntrada("BAIXA_RENDA", true))
            .ComCampos(ItemMinimoNaEntrada("PARENTESCO_MEMBRO_FAMILIA", 0), ItemMinimoNaEntrada("RENDA_MEMBRO", 1)).Construir();

    private static DocumentoExigidoDoModeloInput DocumentoCompletoNaEntrada() => new(
        "HABILITACAO",
        "CERTIDAO",
        new IndeferimentoDoDocumentoDoModeloInput(
            false,
            "RETIRA_A_MODALIDADE",
            [new BaseLegalDoModeloInput("Lei 12.711/2012", "NACIONAL", "VIGENTE", "Art. 3"), new BaseLegalDoModeloInput("Portaria 18/2012", "NACIONAL", "VIGENTE", null)]),
        QuandoNaEntrada("QUILOMBOLA", true),
        NenhumaEscolha,
        new ExigenciaPorOpcaoInput("OPCAO_DE_CURSO", ["MEDICINA"]));

    private static GrupoDeDocumentosDoModeloInput GrupoDeDocumentosCompletoNaEntrada() => new(
        2,
        new IndeferimentoDoGrupoDeDocumentosDoModeloInput("RETIRA_A_MODALIDADE", [new BaseLegalDoModeloInput("Lei 12.711/2012", "NACIONAL", "VIGENTE", "Art. 3")]),
        [DocumentoCompletoNaEntrada(), DocumentoCompletoNaEntrada() with { TipoDocumentoCodigo = "RG" }]);

    private static PredicadoDnf Quando(string dado, bool valor) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!)]).Value!;

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> QuandoNaEntrada(string dado, bool valor) =>
        [[new CondicaoPrecondicaoInput(dado, "IGUAL", JsonSerializer.SerializeToElement(valor))]];
}
