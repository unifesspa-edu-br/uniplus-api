namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

/// <summary>
/// O apresentado do modelo projeta o conteúdo como aplicado, com o catálogo vivo e o cadastro
/// institucional, no mesmo formato que o certame divulgado serve.
/// </summary>
public sealed class ObterFormularioApresentadoDoModeloQueryHandlerTests
{
    private const string Finalidade = "Verificação dos requisitos do processo seletivo.";

    private static readonly PaginaDoModelo Dados = new("DADOS", 0, TipoPaginaFormulario.Secao, null, "Dados", "Dados pessoais", "Atenção", null);
    private static readonly PaginaDoModelo Revisao = new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null);

    private readonly IModeloFormularioRepository _repository = Substitute.For<IModeloFormularioRepository>();
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly ICondicaoAtendimentoRepository _condicoes = Substitute.For<ICondicaoAtendimentoRepository>();
    private readonly IRecursoAcessibilidadeRepository _recursos = Substitute.For<IRecursoAcessibilidadeRepository>();
    private readonly ITipoDeficienciaRepository _tiposDeficiencia = Substitute.For<ITipoDeficienciaRepository>();
    private readonly IBaseLegalDoFadaRepository _basesDoFada = Substitute.For<IBaseLegalDoFadaRepository>();
    private readonly ITermoConsentimentoRepository _termos = Substitute.For<ITermoConsentimentoRepository>();
    private readonly OpcoesDoCadastroInstitucional _cadastro;

    public ObterFormularioApresentadoDoModeloQueryHandlerTests()
    {
        _cadastro = new OpcoesDoCadastroInstitucional(_condicoes, _recursos, _tiposDeficiencia, _basesDoFada);
        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(_ => []);
    }

    [Fact(DisplayName = "Modelo inexistente é recusado como não encontrado e não consulta o catálogo")]
    public async Task Handle_ModeloInexistente_RecusaNaoEncontradoSemConsultarOCatalogo()
    {
        Kernel.Results.Result<FormularioApresentado> resultado = await ObterAsync(Guid.NewGuid());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ModeloFormulario.NaoEncontrado");
        await _dados.DidNotReceiveWithAnyArgs().ListarTodosAsync(default);
    }

    [Fact]
    public async Task Handle_ModeloAntigoDeInscricao_MostraConjuntoDoCodigo()
    {
        DadoCandidato documento = Dado("DOCUMENTO_IDENTIFICACAO", FonteValoresDado.Catalogo);
        documento.AdicionarValorDominio("RG", "RG", 0, true).IsSuccess.Should().BeTrue();
        documento.AdicionarValorDominio("CIN", "CIN", 1, true).IsSuccess.Should().BeTrue();
        documento.AdicionarValorDominio("CNH", "CNH", 2, true).IsSuccess.Should().BeTrue();
        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(_ => [documento]);
        FormularioApresentado resultado = (await ObterAsync(ConsultaDoConjuntoBasicoDoModeloTests.ModeloDeInscricaoAntigo())).Value!;
        resultado.Coleta.Itens.Select(static i => (i.DadoCodigo, i.Ordem, i.Apresentacao.Rotulo)).Should().Equal(
            ConjuntoBasicoDaInscricao.Itens.Select(static i => (i.DadoCodigo!, i.Ordem!.Value, i.Apresentacao!.Rotulo!)));
        resultado.Coleta.Itens.Select(static i => i.Ordem).Should().Equal(Enumerable.Range(0, ConjuntoBasicoDaInscricao.Itens.Count));
        resultado.Regras.Paginas!.SelectMany(static p => p.Itens ?? [])
            .Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO").Regras!.Restricoes!
            .Single().Entradas!.Single().Valores.Should().BeEquivalentTo("RG", "CIN");
    }

    [Fact(DisplayName = "As seções e os campos saem na ordem, com o título")]
    public async Task Handle_Modelo_ProjetaSecoesECamposNaOrdem()
    {
        ModeloFormulario modelo = Modelo(itens: [Item("SEGUNDO", 1), Item("PRIMEIRO", 0)]);

        FormularioApresentado resultado = (await ObterAsync(modelo)).Value!;

        resultado.Titulo.Should().Be("Habilitação");
        resultado.Coleta.Itens.Select(static c => (c.DadoCodigo, c.Ordem, c.PaginaCodigo)).Should().Equal(("PRIMEIRO", 0, "DADOS"), ("SEGUNDO", 1, "DADOS"));
        resultado.Paginas.Should().Equal(
            new PaginaApresentada(
                "DADOS", "DADOS", 0, CodigoComRotulo<TipoPaginaFormulario>.De(TipoPaginaFormulario.Secao), null, new ApresentacaoDaPaginaDto("Dados", "Dados pessoais", "Atenção")),
            new PaginaApresentada(
                "REVISAO", null, 1, CodigoComRotulo<TipoPaginaFormulario>.De(TipoPaginaFormulario.Bloco), CodigoComRotulo<BlocoSistema>.De(BlocoSistema.RevisaoEAceite),
                new ApresentacaoDaPaginaDto("Revisão", null, null)));
    }

    [Fact(DisplayName = "O tipo e o bloco da página saem com o código e o rótulo do catálogo, e a seção sai sem bloco")]
    public async Task Handle_Paginas_LevamTipoEBlocoComRotuloDoCatalogo()
    {
        FormularioApresentado resultado = (await ObterAsync(Modelo(itens: [Item("PRIMEIRO", 0)]))).Value!;

        resultado.Paginas.Select(static p => (p.Tipo.Codigo, p.Tipo.Rotulo)).Should().Equal(
            ("SECAO", CatalogoDe<TipoPaginaFormulario>.Todos().Single(static c => c.Codigo == "SECAO").Rotulo),
            ("BLOCO", CatalogoDe<TipoPaginaFormulario>.Todos().Single(static c => c.Codigo == "BLOCO").Rotulo));
        resultado.Paginas[0].Bloco.Should().BeNull();
        resultado.Paginas[1].Bloco!.Codigo.Should().Be("REVISAO_E_ACEITE");
        resultado.Paginas[1].Bloco!.Rotulo.Should().Be(CatalogoDe<BlocoSistema>.Todos().Single(static c => c.Codigo == "REVISAO_E_ACEITE").Rotulo);
    }

    [Fact(DisplayName = "O tipo de campo da apresentação do campo sai com o código e o rótulo do catálogo")]
    public async Task Handle_Campo_LevaOTipoDeCampoComRotuloDoCatalogo()
    {
        FormularioApresentado resultado = (await ObterAsync(Modelo(itens: [Item("PRIMEIRO", 0)]))).Value!;

        CodigoComRotulo<TipoDeCampo> tipo = resultado.Coleta.Itens.Single().Apresentacao.TipoDeCampo;
        tipo.Codigo.Should().Be("ESCOLHA_UNICA");
        tipo.Rotulo.Should().Be(CatalogoDe<TipoDeCampo>.Todos().Single(static c => c.Codigo == "ESCOLHA_UNICA").Rotulo);
    }

    [Fact(DisplayName = "O campo de seleção global oferta os valores ativos do catálogo, e o que o processo declara sai nulo")]
    public async Task Handle_CampoDeSelecao_OfertaOsValoresDoCatalogo()
    {
        DadoCandidato cor = Dado("COR_RACA", FonteValoresDado.Catalogo);
        cor.AdicionarValorDominio("PRETA", "Preta", 0, ativo: true).IsSuccess.Should().BeTrue();
        cor.AdicionarValorDominio("AMARELA", "Amarela", 1, ativo: false).IsSuccess.Should().BeTrue();
        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(_ => [cor, Dado("MODALIDADE", FonteValoresDado.OpcoesDoProcesso)]);

        FormularioApresentado resultado = (await ObterAsync(Modelo(itens: [Item("COR_RACA", 0), Item("MODALIDADE", 1)]))).Value!;

        resultado.Coleta.Itens.Single(static c => c.DadoCodigo == "COR_RACA").ValoresSelecionaveis.Should().Equal(new ValorSelecionavel("PRETA", "Preta", 0));
        resultado.Coleta.Itens.Single(static c => c.DadoCodigo == "MODALIDADE").ValoresSelecionaveis.Should().BeNull();
    }

    [Fact(DisplayName = "O campo do cadastro institucional oferta o cadastro vivo, que o processo recorta")]
    public async Task Handle_CampoDoCadastroInstitucional_OfertaOCadastroVivo()
    {
        _condicoes.ListarVivosParaLeituraAsync(Arg.Any<CancellationToken>()).Returns([CondicaoAtendimentoEspecializado.Criar("TEA", "Autismo", null).Value!]);
        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(_ => [Dado("CONDICAO_ATENDIMENTO", FonteValoresDado.OpcoesDoProcesso)]);

        FormularioApresentado resultado = (await ObterAsync(Modelo(itens: [Item("CONDICAO_ATENDIMENTO", 0)]))).Value!;

        resultado.Coleta.Itens.Single().ValoresSelecionaveis.Should().Equal(new ValorSelecionavel("TEA", "Autismo", 0));
    }

    [Fact(DisplayName = "O termo sai com o conteúdo da versão escolhida, na ordem do modelo")]
    public async Task Handle_Termo_SaiComOConteudoDaVersaoEscolhida()
    {
        TermoConsentimento termo = TermoPromovido(out TermoConsentimentoVersao versao);
        _termos.ObterPorIdParaLeituraAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);
        ModeloFormulario modelo = Modelo(termos: [new("ACEITE_DADOS", 3, termo.Id, versao.Id, new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Sempre))]);

        FormularioApresentado resultado = (await ObterAsync(modelo)).Value!;

        resultado.Termos.Should().ContainSingle().Which.Should().Be(new TermoApresentado(
            "ACEITE_DADOS",
            "ACEITE_DADOS",
            3,
            termo.Id,
            versao.Id,
            new ConteudoDoTermoDto(termo.Nome, versao.Texto, versao.BaseLegal, versao.Hash)));
    }

    [Fact(DisplayName = "A versão do termo que não está mais no catálogo é defeito do cadastro, não estado a esconder")]
    public async Task Handle_VersaoDoTermoAusente_Lanca()
    {
        TermoConsentimento termo = TermoPromovido(out _);
        _termos.ObterPorIdParaLeituraAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);
        ModeloFormulario modelo = Modelo(termos: [new("ACEITE_DADOS", 0, termo.Id, Guid.NewGuid(), new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Sempre))]);

        Func<Task> obter = () => ObterAsync(modelo);

        await obter.Should().ThrowAsync<InvalidOperationException>().WithMessage("*ACEITE_DADOS*");
    }

    [Fact(DisplayName = "O grupo repetível sai com os campos de cada ocorrência na ordem")]
    public async Task Handle_Grupo_ProjetaOsSubcamposNaOrdem()
    {
        GrupoDoModelo familia = new(
            "FAMILIA", 1, "DADOS", "Composição familiar", new OcorrenciasDoGrupo(1, 3, IncluiCandidato: false), new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Sempre),
            [Subitem("SEGUNDO", 1), Subitem("PRIMEIRO", 0)]);

        FormularioApresentado resultado = (await ObterAsync(Modelo(grupos: [familia]))).Value!;

        GrupoApresentado grupo = resultado.Coleta.Grupos.Should().ContainSingle().Which;
        (grupo.Codigo, grupo.Ordem, grupo.PaginaCodigo, grupo.Rotulo, grupo.Ocorrencias)
            .Should().Be(("FAMILIA", 1, "DADOS", "Composição familiar", new OcorrenciasDoGrupoDto(1, false, 3)));
        grupo.Subitens.Select(static c => c.DadoCodigo).Should().Equal("PRIMEIRO", "SEGUNDO");
    }

    [Fact(DisplayName = "O modelo facultativo que serve à fase de inscrição sai com o conjunto básico, como o obrigatório")]
    public async Task Handle_ModeloFacultativoQueServeAInscricao_SaiComOConjuntoBasico()
    {
        ModeloFormulario modelo = Modelo(new DeclaracaoDoFormulario(ServeAFaseDeInscricao: true, Obrigatorio: false), itens: [Item("CERTIFICADO", 100)]);

        FormularioApresentado resultado = (await ObterAsync(modelo)).Value!;

        resultado.Coleta.Itens.Should().Contain(static c => c.DadoCodigo == "CERTIFICADO").And.HaveCountGreaterThan(1);
    }

    [Fact(DisplayName = "O modelo facultativo de outra fase sai só com os itens do modelo")]
    public async Task Handle_ModeloFacultativoDeOutraFase_SaiSemOConjuntoBasico()
    {
        ModeloFormulario modelo = Modelo(new DeclaracaoDoFormulario(ServeAFaseDeInscricao: false, Obrigatorio: false), itens: [Item("CERTIFICADO", 0)]);

        FormularioApresentado resultado = (await ObterAsync(modelo)).Value!;

        resultado.Coleta.Itens.Select(static c => c.DadoCodigo).Should().Equal("CERTIFICADO");
    }

    [Fact(DisplayName = "O modelo de inscrição sai com o conjunto básico do candidato, como o formulário do processo o terá")]
    public async Task Handle_ModeloDeInscricao_SaiComOConjuntoBasico()
    {
        ModeloFormulario modelo = Modelo(DaInscricao, itens: [Item("CERTIFICADO", 100)]);

        FormularioApresentado resultado = (await ObterAsync(modelo)).Value!;

        resultado.Coleta.Itens.Should().Contain(static c => c.DadoCodigo == "CERTIFICADO").And.HaveCountGreaterThan(1);
    }

    [Fact(DisplayName = "As regras recortadas citam os pressupostos que o modelo declara")]
    public async Task Handle_PressupostoDoModelo_SaiNosPressupostos()
    {
        ModeloFormulario modelo = Modelo(itens: [Item("CERTIFICADO", 0).ComExibicao(Quando("CONCLUSAO_REGULAR", true))], pressupostos: ["CONCLUSAO_REGULAR"]);

        FormularioApresentado resultado = (await ObterAsync(modelo)).Value!;

        resultado.Pressupostos.Dados.Select(static p => p.DadoCodigo).Should().Equal("CONCLUSAO_REGULAR");
        resultado.Pressupostos.DatasDeReferenciaDosDados.Should().BeEmpty();
        resultado.Pressupostos.FusoDoEnvio.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ModeloDeInscricao_ApresentaOrientacoesDoNomeSocial()
    {
        FormularioApresentado formulario = (await ObterAsync(Modelo(DaInscricao))).Value!;
        CampoApresentado pergunta = formulario.Coleta.Itens.Single(static i => i.DadoCodigo == ConjuntoBasicoDaInscricao.DesejaNomeSocial);
        pergunta.Apresentacao.Ajuda.Should().Be(ConjuntoBasicoDaInscricao.AjudaDoCampo(DaInscricao, ConjuntoBasicoDaInscricao.DesejaNomeSocial, null));
        pergunta.AjudaDaOpcaoSim.Should().Be(ConjuntoBasicoDaInscricao.AjudaDaOpcaoSim(DaInscricao, ConjuntoBasicoDaInscricao.DesejaNomeSocial));
        pergunta.ValoresSelecionaveis.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ModeloDeOutraFase_PreservaAjudaGravadaDoNomeSocial()
    {
        ItemDoModelo item = new(ConjuntoBasicoDaInscricao.DesejaNomeSocial, 0, "DADOS",
            new ApresentacaoDoCampo("Nome social", TipoDeCampo.SimOuNao, "Ajuda gravada."),
            null, new RegrasDoCampo(null, Obrigatoriedade.Sempre, []));
        FormularioApresentado formulario = (await ObterAsync(Modelo(DeOutraFaseObrigatoria, itens: [item]))).Value!;
        CampoApresentado pergunta = formulario.Coleta.Itens.Single();
        pergunta.Apresentacao.Ajuda.Should().Be("Ajuda gravada.");
        pergunta.AjudaDaOpcaoSim.Should().BeNull();
        pergunta.ValoresSelecionaveis.Should().BeNull();
    }

    private Task<Kernel.Results.Result<FormularioApresentado>> ObterAsync(ModeloFormulario modelo)
    {
        _repository.ObterPorIdParaLeituraAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        return ObterAsync(modelo.Id);
    }

    private Task<Kernel.Results.Result<FormularioApresentado>> ObterAsync(Guid id) =>
        ObterFormularioApresentadoDoModeloQueryHandler.Handle(
            new ObterFormularioApresentadoDoModeloQuery(id), _repository, _dados, _cadastro, _termos, CancellationToken.None);

    private static TermoConsentimento TermoPromovido(out TermoConsentimentoVersao versao)
    {
        DateTimeOffset agora = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        TermoConsentimento termo = TermoConsentimento.Criar("Termo LGPD", "Texto do termo", "Lei 13.709/2018").Value!;
        termo.MarcarRevisado("usuario.revisor", agora).IsSuccess.Should().BeTrue();
        versao = termo.Promover("usuario.promotor", agora).Value!;
        return termo;
    }

    private static ModeloFormulario Modelo(
        DeclaracaoDoFormulario? declaracao = null,
        IReadOnlyList<ItemDoModelo>? itens = null,
        IReadOnlyList<TermoDoModelo>? termos = null,
        IReadOnlyList<string>? pressupostos = null,
        IReadOnlyList<GrupoDoModelo>? grupos = null)
    {
        Kernel.Results.Result<ModeloFormulario> modelo = ModeloFormulario.Criar(
            "MODELO_DE_TESTE", new DescritivoDoModelo("Modelo de teste", null, null), declaracao ?? DeOutraFaseObrigatoria,
            new ConteudoDoModelo("Habilitação", [Dados, Revisao], itens ?? [], termos ?? [], pressupostos ?? [], grupos ?? []),
            DadosCalculadosDoCatalogo.Nenhum);
        modelo.IsSuccess.Should().BeTrue(modelo.Error?.Message);
        return modelo.Value!;
    }

    private static ItemDoModelo Item(string dado, int ordem) =>
        new(dado, ordem, "DADOS", new ApresentacaoDoCampo(dado, TipoDeCampo.EscolhaUnica), null, new RegrasDoCampo(null, Obrigatoriedade.Sempre, []));

    private static ItemDoModelo Subitem(string dado, int ordem) => Item(dado, ordem) with { PaginaCodigo = null };

    private static PredicadoDnf Quando(string dado, object valor) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!)]).Value!;

    private static DadoCandidato Dado(string codigo, FonteValoresDado fonte) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, fonte, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
}
